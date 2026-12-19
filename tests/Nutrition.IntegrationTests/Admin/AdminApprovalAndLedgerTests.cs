using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Nutrition.Application.Admin;
using Nutrition.Application.Auth;
using Nutrition.Application.Bookings;
using Nutrition.Application.Doctors;
using Nutrition.Domain.Enums;
using Nutrition.Infrastructure.Persistence;
using Xunit;

namespace Nutrition.IntegrationTests.Admin;

[Collection("SqlServerIntegration")]
public sealed class AdminApprovalAndLedgerTests : IAsyncLifetime
{
    private readonly string _dbName = $"NutritionAdminTest_{Guid.NewGuid():N}";
    private readonly string _tempFilesDir = Path.Combine(Path.GetTempPath(), $"nutrition_admin_files_{Guid.NewGuid():N}");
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
                builder.UseSetting("SeedAdmin:Email", "admin.test@nutrition.eg");
                builder.UseSetting("SeedAdmin:Password", "AdminPass2026!");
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
    public async Task AdminWorkflow_PaymentApproveWrites3LedgerRows_PayoutGuardBlocks_CancelRefundVoids_SuspendRevokesTokens()
    {
        var adminClient = _factory.CreateClient();
        var doctorClient = _factory.CreateClient();
        var patientClient = _factory.CreateClient();

        // 1. Login as seeded Admin
        var adminLogin = await adminClient.PostAsJsonAsync("/api/v1/auth/login",
            new LoginRequest("admin.test@nutrition.eg", "AdminPass2026!"));
        Assert.Equal(HttpStatusCode.OK, adminLogin.StatusCode);
        var adminAuth = (await adminLogin.Content.ReadFromJsonAsync<AuthResponse>())!;
        adminClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", adminAuth.AccessToken);

        // 2. Register Doctor -> Admin approves via API -> audit log written
        using var docForm = new MultipartFormDataContent();
        docForm.Add(new StringContent("د. نادية سالم"), "FullName");
        docForm.Add(new StringContent("dr.nadia@example.com"), "Email");
        docForm.Add(new StringContent("DoctorPass1"), "Password");
        docForm.Add(new StringContent("Clinical Nutrition"), "Specialty");
        docForm.Add(new StringContent("400"), "SessionPriceEgp");
        docForm.Add(new StringContent("45"), "SessionDurationMinutes");
        docForm.Add(new StringContent("EG-LIC-999"), "LicenseNumber");
        docForm.Add(new ByteArrayContent("%PDF-1.7\nLicense"u8.ToArray()), "LicenseFile", "license.pdf");

        var docAuth = (await (await doctorClient.PostAsync("/api/v1/auth/register/doctor", docForm))
            .Content.ReadFromJsonAsync<AuthResponse>())!;
        doctorClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", docAuth.AccessToken);

        var approveDocResp = await adminClient.PostAsync($"/api/v1/admin/doctors/{docAuth.User.Id}/approve", null);
        Assert.Equal(HttpStatusCode.NoContent, approveDocResp.StatusCode);

        // 3. Doctor creates slot -> Patient holds -> uploads payment proof
        var startUtc = DateTime.UtcNow.AddDays(2).Date.AddHours(15);
        var slot = (await (await doctorClient.PostAsJsonAsync("/api/v1/doctor/slots",
            new CreateSlotRequest(startUtc, startUtc.AddMinutes(45)))).Content.ReadFromJsonAsync<DoctorSlotDto>())!;

        var patAuth = (await (await patientClient.PostAsJsonAsync("/api/v1/auth/register/patient",
            new RegisterPatientRequest("يوسف طارق", "youssef@example.com", "PatientPass1", "ar", "المعادي")))
            .Content.ReadFromJsonAsync<AuthResponse>())!;
        patientClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", patAuth.AccessToken);

        var booking = (await (await patientClient.PostAsJsonAsync("/api/v1/bookings/hold",
            new HoldSlotRequest(slot.Id))).Content.ReadFromJsonAsync<BookingDetailDto>())!;

        using var payForm = new MultipartFormDataContent();
        payForm.Add(new StringContent("InstaPay"), "Method");
        payForm.Add(new StringContent("IPN-ADMIN-TEST-01"), "ReferenceNumber");
        payForm.Add(new StringContent("400"), "SubmittedAmount");
        payForm.Add(new ByteArrayContent([0xFF, 0xD8, 0xFF, 0xE0, 0x00, 0x10]), "Screenshot", "proof.jpg");
        var payment = (await (await patientClient.PostAsync($"/api/v1/bookings/{booking.Id}/payment", payForm))
            .Content.ReadFromJsonAsync<ManualPaymentSummaryDto>())!;

        // 4. Admin approves payment -> writes 3 ledger rows + AuditLog
        var approvePayResp = await adminClient.PostAsync($"/api/v1/admin/payments/{payment.Id}/approve", null);
        Assert.Equal(HttpStatusCode.NoContent, approvePayResp.StatusCode);

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var entries = await db.LedgerEntries.Where(l => l.BookingId == booking.Id).ToListAsync();
            Assert.Equal(3, entries.Count);
            Assert.Contains(entries, e => e.EntryType == LedgerEntryType.PaymentReceived && e.Amount == 400m);
            Assert.Contains(entries, e => e.EntryType == LedgerEntryType.CommissionEarned && e.Amount == 60m);
            Assert.Contains(entries, e => e.EntryType == LedgerEntryType.DoctorPayable && e.Amount == 340m);
            Assert.True(await db.AdminAuditLogs.AnyAsync(a => a.Action == "ApprovePayment"));
        }

        // 5. Payout guard blocks paying doctor while booking is still Confirmed (not Completed)
        var prematurePayout = await adminClient.PostAsJsonAsync(
            $"/api/v1/admin/ledger/payouts/{booking.Id}/mark-paid",
            new MarkTransferPaidRequest("INSTAPAY-OUT-01", "Early payout"));
        Assert.Equal(HttpStatusCode.Conflict, prematurePayout.StatusCode);

        // 6. Admin cancel-refund voids CommissionEarned & DoctorPayable and creates RefundDue -> then MarkRefundPaid succeeds
        var cancelRefund = await adminClient.PostAsJsonAsync(
            $"/api/v1/admin/bookings/{booking.Id}/cancel-refund",
            new RejectWithReasonRequest("Doctor no-show"));
        Assert.Equal(HttpStatusCode.NoContent, cancelRefund.StatusCode);

        var markRefundPaid = await adminClient.PostAsJsonAsync(
            $"/api/v1/admin/ledger/refunds/{booking.Id}/mark-paid",
            new MarkTransferPaidRequest("INSTAPAY-REFUND-01", "Sent back to patient"));
        Assert.Equal(HttpStatusCode.NoContent, markRefundPaid.StatusCode);

        // 7. Suspend patient -> immediately revokes refresh tokens and blocks JWT access
        var suspendResp = await adminClient.PostAsync($"/api/v1/admin/users/{patAuth.User.Id}/suspend", null);
        Assert.Equal(HttpStatusCode.NoContent, suspendResp.StatusCode);

        var meAfterSuspend = await patientClient.GetAsync("/api/v1/account/me");
        Assert.Equal(HttpStatusCode.Unauthorized, meAfterSuspend.StatusCode);
    }
}
