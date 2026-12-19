using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Nutrition.Application.Auth;
using Nutrition.Application.Bookings;
using Nutrition.Application.Doctors;
using Nutrition.Domain.Entities;
using Nutrition.Domain.Enums;
using Nutrition.Infrastructure.BackgroundJobs;
using Nutrition.Infrastructure.Persistence;
using Xunit;

namespace Nutrition.IntegrationTests.Bookings;

[Collection("SqlServerIntegration")]
public sealed class BookingConcurrencyAndPaymentTests : IAsyncLifetime
{
    private readonly string _dbName = $"NutritionBookingsTest_{Guid.NewGuid():N}";
    private readonly string _tempFilesDir = Path.Combine(Path.GetTempPath(), $"nutrition_booking_files_{Guid.NewGuid():N}");
    private WebApplicationFactory<Program> _factory = null!;

    public Task InitializeAsync()
    {
        Directory.CreateDirectory(_tempFilesDir);

        var connectionString =
            $"Server=.\\SQLEXPRESS;Database={_dbName};Trusted_Connection=True;TrustServerCertificate=True;MultipleActiveResultSets=True";

        _factory = new WebApplicationFactory<Program>()
            .WithWebHostBuilder(builder =>
            {
                builder.UseEnvironment("Development");
                builder.UseSetting("ConnectionStrings:DefaultConnection", connectionString);
                builder.UseSetting("Jwt:SigningKey", "INTEGRATION_TEST_SECRET_KEY_AT_LEAST_32_CHARACTERS");
                builder.UseSetting("FileStorage:RootPath", _tempFilesDir);
                builder.UseSetting("RateLimiting:AuthPermitLimit", "100");
            });

        return Task.CompletedTask;
    }

    public async Task DisposeAsync()
    {
        try
        {
            if (_factory is not null)
            {
                using var scope = _factory.Services.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                var connectedDb = db.Database.GetDbConnection().Database;
                if (string.IsNullOrWhiteSpace(connectedDb)
                    || string.Equals(connectedDb, "NutritionDb", StringComparison.OrdinalIgnoreCase)
                    || !string.Equals(connectedDb, _dbName, StringComparison.Ordinal))
                {
                    throw new InvalidOperationException(
                        $"SAFETY ABORT: Refusing to delete database '{connectedDb}' because it does not match test database '{_dbName}'.");
                }

                await db.Database.EnsureDeletedAsync();
            }
        }
        finally
        {
            if (_factory is not null)
            {
                await _factory.DisposeAsync();
            }

            if (Directory.Exists(_tempFilesDir))
            {
                Directory.Delete(_tempFilesDir, recursive: true);
            }
        }
    }

    [Fact]
    public async Task ConcurrentHolds_PaymentProtectsFromExpiry_DuplicateRefBlocked_MeetMasking_AndReview()
    {
        var doctorClient = _factory.CreateClient();
        var patient1Client = _factory.CreateClient();
        var patient2Client = _factory.CreateClient();

        // 1. Register & approve doctor, publish 2 future slots
        var doctorAuth = await RegisterApprovedDoctorAsync(doctorClient, "dr.booking@example.com");
        doctorClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", doctorAuth.AccessToken);

        var slot1Start = DateTime.UtcNow.AddDays(3).Date.AddHours(14);
        var slot1 = await (await doctorClient.PostAsJsonAsync("/api/v1/doctor/slots",
            new CreateSlotRequest(slot1Start, slot1Start.AddMinutes(45)))).Content.ReadFromJsonAsync<DoctorSlotDto>();

        var slot2Start = DateTime.UtcNow.AddDays(3).Date.AddHours(16);
        var slot2 = await (await doctorClient.PostAsJsonAsync("/api/v1/doctor/slots",
            new CreateSlotRequest(slot2Start, slot2Start.AddMinutes(45)))).Content.ReadFromJsonAsync<DoctorSlotDto>();

        // 2. Register 2 patients
        var p1Auth = await RegisterPatientAsync(patient1Client, "p1@example.com");
        var p2Auth = await RegisterPatientAsync(patient2Client, "p2@example.com");
        patient1Client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", p1Auth.AccessToken);
        patient2Client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", p2Auth.AccessToken);

        // 3. Concurrent holds on slot1 -> exactly one 201 and one 409
        var holdTasks = new[]
        {
            patient1Client.PostAsJsonAsync("/api/v1/bookings/hold", new HoldSlotRequest(slot1!.Id)),
            patient2Client.PostAsJsonAsync("/api/v1/bookings/hold", new HoldSlotRequest(slot1.Id))
        };
        var holdResponses = await Task.WhenAll(holdTasks);
        var statuses = holdResponses.Select(r => r.StatusCode).OrderBy(s => s).ToArray();
        Assert.Equal([HttpStatusCode.Created, HttpStatusCode.Conflict], statuses);

        var winnerIndex = holdResponses[0].StatusCode == HttpStatusCode.Created ? 0 : 1;
        var winnerClient = winnerIndex == 0 ? patient1Client : patient2Client;
        var otherClient = winnerIndex == 0 ? patient2Client : patient1Client;
        var booking1 = await holdResponses[winnerIndex].Content.ReadFromJsonAsync<BookingDetailDto>();
        Assert.NotNull(booking1);
        Assert.Equal("Held", booking1!.Status);
        Assert.Null(booking1.GoogleMeetUrl);

        // 4. Upload manual payment proof -> transitions to AwaitingReview and clears HoldExpiresAtUtc
        var pay1Resp = await UploadPaymentAsync(winnerClient, booking1.Id, "InstaPay", "ipn-9988 7766", 450m);
        Assert.Equal(HttpStatusCode.Created, pay1Resp.StatusCode);

        // 5. Run HoldExpirationWorker -> booking with uploaded payment must NOT expire
        var worker = _factory.Services.GetRequiredService<HoldExpirationWorker>();
        await worker.ExpireStaleHoldsOnceAsync();

        var afterWorker = await winnerClient.GetFromJsonAsync<BookingDetailDto>($"/api/v1/bookings/{booking1.Id}");
        Assert.Equal("AwaitingReview", afterWorker!.Status);
        Assert.Null(afterWorker.HoldExpiresAtUtc);
        Assert.Null(afterWorker.GoogleMeetUrl);

        // 6. Patient cannot cancel while AwaitingReview (409)
        var cancelWhileReview = await winnerClient.PostAsJsonAsync(
            $"/api/v1/bookings/{booking1.Id}/cancel",
            new CancelBookingRequest("Changed my mind"));
        Assert.Equal(HttpStatusCode.Conflict, cancelWhileReview.StatusCode);

        // 7. Reusing the same sender phone/InstaPay number on another booking is allowed
        var booking2 = await (await otherClient.PostAsJsonAsync("/api/v1/bookings/hold",
            new HoldSlotRequest(slot2!.Id))).Content.ReadFromJsonAsync<BookingDetailDto>();

        var reuseSenderResp = await UploadPaymentAsync(otherClient, booking2!.Id, "InstaPay", "IPN99887766", 450m);
        Assert.Equal(HttpStatusCode.Created, reuseSenderResp.StatusCode);

        // 8. Simulate Admin confirming booking1 -> Doctor sets Meet link -> Patient sees Meet link
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var b = await db.Bookings.FirstAsync(x => x.Id == booking1.Id);
            b.Status = BookingStatus.Confirmed;
            b.SessionStartAtUtc = DateTime.UtcNow.AddMinutes(-10); // ready to complete
            b.SessionEndAtUtc = DateTime.UtcNow.AddMinutes(35);
            await db.SaveChangesAsync();
        }

        var meetResp = await doctorClient.PutAsJsonAsync(
            $"/api/v1/doctor/bookings/{booking1.Id}/meet-link",
            new SetMeetLinkRequest("https://meet.google.com/abc-defg-hij"));
        Assert.Equal(HttpStatusCode.OK, meetResp.StatusCode);

        var confirmedDetail = await winnerClient.GetFromJsonAsync<BookingDetailDto>($"/api/v1/bookings/{booking1.Id}");
        Assert.Equal("https://meet.google.com/abc-defg-hij", confirmedDetail!.GoogleMeetUrl);

        // 9. Doctor completes session -> Patient submits one review -> second review blocked (409)
        var completeResp = await doctorClient.PostAsync($"/api/v1/doctor/bookings/{booking1.Id}/complete", null);
        Assert.Equal(HttpStatusCode.OK, completeResp.StatusCode);

        var review1 = await winnerClient.PostAsJsonAsync(
            $"/api/v1/bookings/{booking1.Id}/review",
            new SubmitReviewRequest(5, "Excellent consultation"));
        Assert.Equal(HttpStatusCode.Created, review1.StatusCode);

        var review2 = await winnerClient.PostAsJsonAsync(
            $"/api/v1/bookings/{booking1.Id}/review",
            new SubmitReviewRequest(4, "Duplicate review"));
        Assert.Equal(HttpStatusCode.Conflict, review2.StatusCode);

        var docDetail = await doctorClient.GetFromJsonAsync<DoctorDetailDto>($"/api/v1/doctors/{doctorAuth.User.Id}");
        Assert.Equal(5.00m, docDetail!.AverageRating);
        Assert.Equal(1, docDetail.ReviewCount);
    }

    [Fact]
    public async Task DoctorCancelConfirmed_VoidsPayableAndCreatesRefundDue()
    {
        var doctorClient = _factory.CreateClient();
        var patientClient = _factory.CreateClient();

        var doctorAuth = await RegisterApprovedDoctorAsync(doctorClient, "dr.cancel@example.com");
        var patientAuth = await RegisterPatientAsync(patientClient, "pat.cancel@example.com");
        doctorClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", doctorAuth.AccessToken);
        patientClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", patientAuth.AccessToken);

        var startUtc = DateTime.UtcNow.AddHours(6); // < 24h, but doctor cancel STILL gives full refund!
        var slot = await (await doctorClient.PostAsJsonAsync("/api/v1/doctor/slots",
            new CreateSlotRequest(startUtc, startUtc.AddMinutes(45)))).Content.ReadFromJsonAsync<DoctorSlotDto>();

        var booking = await (await patientClient.PostAsJsonAsync("/api/v1/bookings/hold",
            new HoldSlotRequest(slot!.Id))).Content.ReadFromJsonAsync<BookingDetailDto>();

        // Seed confirmed status + PaymentReceived/CommissionEarned/DoctorPayable ledger entries
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var b = await db.Bookings.FirstAsync(x => x.Id == booking!.Id);
            b.Status = BookingStatus.Confirmed;
            b.HoldExpiresAtUtc = null;

            db.LedgerEntries.AddRange(
                new LedgerEntry
                {
                    Id = Guid.NewGuid(), BookingId = b.Id, DoctorId = b.DoctorId, PatientId = b.PatientId,
                    EntryType = LedgerEntryType.PaymentReceived, Amount = b.GrossAmount,
                    TriggeredByUserId = doctorAuth.User.Id, CreatedAtUtc = DateTime.UtcNow
                },
                new LedgerEntry
                {
                    Id = Guid.NewGuid(), BookingId = b.Id, DoctorId = b.DoctorId, PatientId = b.PatientId,
                    EntryType = LedgerEntryType.CommissionEarned, Amount = b.CommissionAmount,
                    TriggeredByUserId = doctorAuth.User.Id, CreatedAtUtc = DateTime.UtcNow
                },
                new LedgerEntry
                {
                    Id = Guid.NewGuid(), BookingId = b.Id, DoctorId = b.DoctorId, PatientId = b.PatientId,
                    EntryType = LedgerEntryType.DoctorPayable, Amount = b.DoctorNetAmount,
                    TriggeredByUserId = doctorAuth.User.Id, CreatedAtUtc = DateTime.UtcNow
                });
            await db.SaveChangesAsync();
        }

        var cancelResp = await doctorClient.PostAsJsonAsync(
            $"/api/v1/doctor/bookings/{booking!.Id}/cancel",
            new CancelBookingRequest("Clinic emergency"));
        Assert.Equal(HttpStatusCode.OK, cancelResp.StatusCode);

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var entries = await db.LedgerEntries.Where(l => l.BookingId == booking.Id).ToListAsync();
            Assert.True(entries.Single(e => e.EntryType == LedgerEntryType.CommissionEarned).IsVoided);
            Assert.True(entries.Single(e => e.EntryType == LedgerEntryType.DoctorPayable).IsVoided);
            Assert.Contains(entries, e => e.EntryType == LedgerEntryType.RefundDue && e.Amount == booking.GrossAmountEgp);
        }
    }

    [Fact]
    public async Task ArabicLocale_MultipartDecimalFields_BindCleanly_AndPreserveArabicUiCulture()
    {
        var doctorClient = _factory.CreateClient();
        var patientClient = _factory.CreateClient();
        doctorClient.DefaultRequestHeaders.AcceptLanguage.ParseAdd("ar");
        patientClient.DefaultRequestHeaders.AcceptLanguage.ParseAdd("ar");

        // 1. Register doctor with a decimal SessionPriceEgp under Accept-Language: ar
        var doctorAuth = await RegisterApprovedDoctorAsync(doctorClient, "dr.arabic.decimal@example.com", "450.50");
        doctorClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", doctorAuth.AccessToken);

        var startUtc = DateTime.UtcNow.AddDays(3).Date.AddHours(12);
        var slot = await (await doctorClient.PostAsJsonAsync("/api/v1/doctor/slots",
            new CreateSlotRequest(startUtc, startUtc.AddMinutes(45)))).Content.ReadFromJsonAsync<DoctorSlotDto>();

        // 2. Register patient and hold slot
        var patientAuth = await RegisterPatientAsync(patientClient, "pat.arabic.decimal@example.com");
        patientClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", patientAuth.AccessToken);

        var booking = await (await patientClient.PostAsJsonAsync("/api/v1/bookings/hold",
            new HoldSlotRequest(slot!.Id))).Content.ReadFromJsonAsync<BookingDetailDto>();
        Assert.NotNull(booking);

        // 3. Submit manual payment proof with "550.0" under Accept-Language: ar
        var payResp = await UploadPaymentAsync(patientClient, booking!.Id, "InstaPay", "01345678900", 550.0m, "550.0");
        Assert.Equal(HttpStatusCode.Created, payResp.StatusCode);
        var summary = await payResp.Content.ReadFromJsonAsync<ManualPaymentSummaryDto>();
        Assert.NotNull(summary);
        Assert.Equal(550.00m, summary!.SubmittedAmount);

        // 4. Verify CurrentUICulture remains "ar" for localized responses
        var policyResp = await patientClient.GetAsync("/api/v1/legal/privacy-policy");
        Assert.Equal(HttpStatusCode.OK, policyResp.StatusCode);
        var policy = await policyResp.Content.ReadFromJsonAsync<PrivacyPolicyDto>();
        Assert.NotNull(policy);
        Assert.Equal("ar", policy!.Locale);
    }

    private async Task<AuthResponse> RegisterApprovedDoctorAsync(
        HttpClient client,
        string email,
        string sessionPriceEgp = "450")
    {
        using var form = new MultipartFormDataContent();
        form.Add(new StringContent("د. كريم عادل"), "FullName");
        form.Add(new StringContent(email), "Email");
        form.Add(new StringContent("DoctorPass1"), "Password");
        form.Add(new StringContent("Clinical Nutrition"), "Specialty");
        form.Add(new StringContent(sessionPriceEgp), "SessionPriceEgp");
        form.Add(new StringContent("45"), "SessionDurationMinutes");
        form.Add(new StringContent("EG-LIC-777"), "LicenseNumber");
        form.Add(new ByteArrayContent("%PDF-1.7\nLicense"u8.ToArray()), "LicenseFile", "license.pdf");

        var resp = await client.PostAsync("/api/v1/auth/register/doctor", form);
        Assert.Equal(HttpStatusCode.Created, resp.StatusCode);
        var auth = (await resp.Content.ReadFromJsonAsync<AuthResponse>())!;

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var profile = await db.DoctorProfiles.FirstAsync(d => d.UserId == auth.User.Id);
        profile.ApprovalStatus = ApprovalStatus.Approved;
        await db.SaveChangesAsync();

        return auth;
    }

    private static async Task<AuthResponse> RegisterPatientAsync(HttpClient client, string email)
    {
        var resp = await client.PostAsJsonAsync("/api/v1/auth/register/patient",
            new RegisterPatientRequest("منى حسن", email, "PatientPass1", "ar", "المعادي"));
        Assert.Equal(HttpStatusCode.Created, resp.StatusCode);
        return (await resp.Content.ReadFromJsonAsync<AuthResponse>())!;
    }

    private static Task<HttpResponseMessage> UploadPaymentAsync(
        HttpClient client,
        Guid bookingId,
        string method,
        string reference,
        decimal amount,
        string? rawAmountOverride = null)
    {
        var form = new MultipartFormDataContent();
        form.Add(new StringContent(method), "Method");
        form.Add(new StringContent(reference), "ReferenceNumber");
        form.Add(new StringContent(rawAmountOverride ?? amount.ToString(System.Globalization.CultureInfo.InvariantCulture)), "SubmittedAmount");
        form.Add(new ByteArrayContent([0xFF, 0xD8, 0xFF, 0xE0, 0x00, 0x10]), "Screenshot", "receipt.jpg");
        return client.PostAsync($"/api/v1/bookings/{bookingId}/payment", form);
    }
}
