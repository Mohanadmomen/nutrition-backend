using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Nutrition.Application.Auth;
using Nutrition.Application.Common.Models;
using Nutrition.Application.Doctors;
using Nutrition.Domain.Enums;
using Nutrition.Infrastructure.Persistence;
using Xunit;

namespace Nutrition.IntegrationTests.Doctors;

[Collection("SqlServerIntegration")]
public sealed class DoctorDirectoryAndSlotsTests : IAsyncLifetime
{
    private readonly string _dbName = $"NutritionDoctorsTest_{Guid.NewGuid():N}";
    private readonly string _tempFilesDir = Path.Combine(Path.GetTempPath(), $"nutrition_test_files_{Guid.NewGuid():N}");
    private WebApplicationFactory<Program> _factory = null!;
    private HttpClient _client = null!;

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
                builder.UseSetting("SeedSampleData", "false");
                builder.UseSetting("RateLimiting:AuthPermitLimit", "50");
            });

        _client = _factory.CreateClient();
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
            _client?.Dispose();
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
    public async Task DoctorLifecycle_UnapprovedHidden_PrivateFileProtected_ApprovalEnablesSlots_ResubmitWorks()
    {
        // 1. Register Doctor with valid PDF license
        using var form = new MultipartFormDataContent();
        form.Add(new StringContent("د. سارة أحمد"), "FullName");
        form.Add(new StringContent("dr.sara@example.com"), "Email");
        form.Add(new StringContent("DoctorPass1"), "Password");
        form.Add(new StringContent("Clinical Nutrition"), "Specialty");
        form.Add(new StringContent("450"), "SessionPriceEgp");
        form.Add(new StringContent("45"), "SessionDurationMinutes");
        form.Add(new StringContent("EG-LIC-2026"), "LicenseNumber");

        var pdfContent = new ByteArrayContent("%PDF-1.7\nFake PDF body"u8.ToArray());
        pdfContent.Headers.ContentType = new MediaTypeHeaderValue("application/pdf");
        form.Add(pdfContent, "LicenseFile", "license.pdf");

        var regResponse = await _client.PostAsync("/api/v1/auth/register/doctor", form);
        Assert.Equal(HttpStatusCode.Created, regResponse.StatusCode);

        var doctorAuth = await regResponse.Content.ReadFromJsonAsync<AuthResponse>();
        Assert.NotNull(doctorAuth);
        Assert.Equal("Doctor", doctorAuth!.User.Role);
        Assert.Equal("Pending", doctorAuth.User.ApprovalStatus);

        // 2. Unapproved doctor must NOT appear in public directory
        var browseBefore = await _client.GetFromJsonAsync<PagedResult<DoctorListItemDto>>("/api/v1/doctors");
        Assert.NotNull(browseBefore);
        Assert.Empty(browseBefore!.Items);

        // 3. Another patient must be blocked (403) from downloading the doctor's private license
        var patientReg = await _client.PostAsJsonAsync("/api/v1/auth/register/patient",
            new RegisterPatientRequest("Omar Ali", "omar@example.com", "PatientPass1", "en", "Maadi"));
        var patientAuth = await patientReg.Content.ReadFromJsonAsync<AuthResponse>();

        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", doctorAuth.AccessToken);
        var doctorProfile = await _client.GetFromJsonAsync<MyDoctorProfileDto>("/api/v1/doctor/profile");
        Assert.NotNull(doctorProfile);

        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", patientAuth!.AccessToken);
        var forbiddenFile = await _client.GetAsync($"/api/v1/files/{doctorProfile!.LicenseFileId}");
        Assert.Equal(HttpStatusCode.Forbidden, forbiddenFile.StatusCode);

        // 4. Reject doctor in DB, then verify resubmit-verification resets Rejected -> Pending
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var entity = await db.DoctorProfiles.FirstAsync(d => d.UserId == doctorAuth.User.Id);
            entity.ApprovalStatus = ApprovalStatus.Rejected;
            entity.RejectionReason = "Blurry scan";
            await db.SaveChangesAsync();
        }

        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", doctorAuth.AccessToken);
        using var resubmitForm = new MultipartFormDataContent();
        resubmitForm.Add(new StringContent("EG-LIC-2026-V2"), "licenseNumber");
        var pdfContent2 = new ByteArrayContent("%PDF-1.7\nClearer PDF"u8.ToArray());
        resubmitForm.Add(pdfContent2, "licenseFile", "license-clear.pdf");

        var resubmitResp = await _client.PostAsync("/api/v1/doctor/resubmit-verification", resubmitForm);
        Assert.Equal(HttpStatusCode.OK, resubmitResp.StatusCode);
        var resubmitted = await resubmitResp.Content.ReadFromJsonAsync<MyDoctorProfileDto>();
        Assert.Equal("Pending", resubmitted!.ApprovalStatus);
        Assert.Null(resubmitted.RejectionReason);

        // 5. Approve doctor in DB -> now visible in directory & can publish slots (with overlap blocked)
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var entity = await db.DoctorProfiles.FirstAsync(d => d.UserId == doctorAuth.User.Id);
            entity.ApprovalStatus = ApprovalStatus.Approved;
            await db.SaveChangesAsync();
        }

        var browseAfter = await _client.GetFromJsonAsync<PagedResult<DoctorListItemDto>>("/api/v1/doctors");
        Assert.Single(browseAfter!.Items);
        Assert.Equal("د. سارة أحمد", browseAfter.Items[0].FullName);

        var startUtc = DateTime.UtcNow.AddDays(2).Date.AddHours(14);
        var slotResp = await _client.PostAsJsonAsync("/api/v1/doctor/slots",
            new CreateSlotRequest(startUtc, startUtc.AddMinutes(45)));
        Assert.Equal(HttpStatusCode.Created, slotResp.StatusCode);

        var overlapResp = await _client.PostAsJsonAsync("/api/v1/doctor/slots",
            new CreateSlotRequest(startUtc.AddMinutes(15), startUtc.AddMinutes(60)));
        Assert.Equal(HttpStatusCode.Conflict, overlapResp.StatusCode);
    }
}
