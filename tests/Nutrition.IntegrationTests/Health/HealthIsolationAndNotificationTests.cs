using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Nutrition.Application.Auth;
using Nutrition.Application.Common.Interfaces;
using Nutrition.Application.HealthTracking;
using Nutrition.Application.Notifications;
using Nutrition.Infrastructure.Persistence;
using Xunit;

namespace Nutrition.IntegrationTests.Health;

[Collection("SqlServerIntegration")]
public sealed class HealthIsolationAndNotificationTests : IAsyncLifetime
{
    private readonly string _dbName = $"NutritionHealthTest_{Guid.NewGuid():N}";
    private WebApplicationFactory<Program> _factory = null!;

    public Task InitializeAsync()
    {
        var connectionString =
            $"Server=.\\SQLEXPRESS;Database={_dbName};Trusted_Connection=True;TrustServerCertificate=True;MultipleActiveResultSets=True";

        _factory = new WebApplicationFactory<Program>()
            .WithWebHostBuilder(builder =>
            {
                builder.UseEnvironment("Development");
                builder.UseSetting("ConnectionStrings:DefaultConnection", connectionString);
                builder.UseSetting("Jwt:SigningKey", "INTEGRATION_TEST_SECRET_KEY_AT_LEAST_32_CHARACTERS");
                builder.UseSetting("Fcm:Enabled", "false");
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
        }
    }

    [Fact]
    public async Task PatientHealthData_StrictlyIsolated_AndInAppNotificationsWorkWhenFcmDisabled()
    {
        var patientAClient = _factory.CreateClient();
        var patientBClient = _factory.CreateClient();

        var patA = (await (await patientAClient.PostAsJsonAsync("/api/v1/auth/register/patient",
            new RegisterPatientRequest("Patient A", "pata@example.com", "PatientPass1", "ar", "Maadi")))
            .Content.ReadFromJsonAsync<AuthResponse>())!;
        var patB = (await (await patientBClient.PostAsJsonAsync("/api/v1/auth/register/patient",
            new RegisterPatientRequest("Patient B", "patb@example.com", "PatientPass1", "en", "Zamalek")))
            .Content.ReadFromJsonAsync<AuthResponse>())!;

        patientAClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", patA.AccessToken);
        patientBClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", patB.AccessToken);

        // 1. Patient A logs weight, water, and a meal
        var weight = (await (await patientAClient.PostAsJsonAsync("/api/v1/health/weights",
            new LogWeightRequest(78.5m, null, "Morning weigh-in"))).Content.ReadFromJsonAsync<WeightLogDto>())!;

        await patientAClient.PostAsJsonAsync("/api/v1/health/water/logs", new LogWaterRequest(500, null));
        await patientAClient.PostAsJsonAsync("/api/v1/health/meals",
            new LogMealRequest("Breakfast", "Oats with berries", 350, null));

        // 2. Patient A's summary reflects today's Cairo totals
        var summaryA = await patientAClient.GetFromJsonAsync<HealthSummaryDto>("/api/v1/health/summary");
        Assert.Equal(78.5m, summaryA!.LatestWeightKg);
        Assert.Equal(500, summaryA.TodayWaterMl);
        Assert.Equal(1, summaryA.TodayMealCount);
        Assert.Equal(350, summaryA.TodayEstimatedCalories);

        // 3. Patient B sees ZERO of Patient A's data and gets 404 trying to delete Patient A's weight log
        var weightsB = await patientBClient.GetFromJsonAsync<List<WeightLogDto>>("/api/v1/health/weights");
        Assert.Empty(weightsB!);

        var crossDelete = await patientBClient.DeleteAsync($"/api/v1/health/weights/{weight.Id}");
        Assert.Equal(HttpStatusCode.NotFound, crossDelete.StatusCode);

        // 4. Send notification with Fcm:Enabled = false -> recorded in NotificationLogs inbox cleanly
        using (var scope = _factory.Services.CreateScope())
        {
            var push = scope.ServiceProvider.GetRequiredService<IPushNotificationService>();
            await push.SendToUserAsync(
                patA.User.Id,
                "BookingConfirmed",
                "Session Confirmed",
                "تم تأكيد الجلسة",
                "Your nutrition session is confirmed.",
                "تم تأكيد جلسة التغذية الخاصة بك.");
        }

        var inbox = await patientAClient.GetFromJsonAsync<List<NotificationDto>>("/api/v1/notifications");
        Assert.Single(inbox!);
        Assert.False(inbox![0].IsRead);

        var markReadResp = await patientAClient.PostAsync($"/api/v1/notifications/{inbox[0].Id}/read", null);
        Assert.Equal(HttpStatusCode.NoContent, markReadResp.StatusCode);

        var inboxAfter = await patientAClient.GetFromJsonAsync<List<NotificationDto>>("/api/v1/notifications");
        Assert.True(inboxAfter![0].IsRead);
    }
}
