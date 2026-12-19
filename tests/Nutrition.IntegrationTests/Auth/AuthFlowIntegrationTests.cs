using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Nutrition.Application.Auth;
using Nutrition.Infrastructure.Persistence;
using Xunit;

namespace Nutrition.IntegrationTests.Auth;

[Collection("SqlServerIntegration")]
public sealed class AuthFlowIntegrationTests : IAsyncLifetime
{
    private readonly string _dbName = $"NutritionTest_{Guid.NewGuid():N}";
    private WebApplicationFactory<Program> _factory = null!;
    private HttpClient _client = null!;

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
                builder.UseSetting("RateLimiting:AuthPermitLimit", "10");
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
        }
    }

    [Fact]
    public async Task FullPatientAuthLifecycle_RegisterLoginRefreshDeleteAndReRegister()
    {
        var email = "sara.patient@example.com";

        // 1. Register Patient (Arabic name verifies nvarchar storage)
        var regResponse = await _client.PostAsJsonAsync("/api/v1/auth/register/patient",
            new RegisterPatientRequest("سارة محمود", email, "CairoPass1", "ar", "المعادي"));
        Assert.Equal(HttpStatusCode.Created, regResponse.StatusCode);

        var regAuth = await regResponse.Content.ReadFromJsonAsync<AuthResponse>();
        Assert.NotNull(regAuth);
        Assert.Equal("سارة محمود", regAuth!.User.FullName);
        Assert.Equal("Patient", regAuth.User.Role);
        Assert.Equal("ar", regAuth.User.PreferredLocale);

        // 2. Call /account/me with JWT
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", regAuth.AccessToken);
        var meResponse = await _client.GetAsync("/api/v1/account/me");
        Assert.Equal(HttpStatusCode.OK, meResponse.StatusCode);
        var me = await meResponse.Content.ReadFromJsonAsync<UserSummaryDto>();
        Assert.Equal("سارة محمود", me!.FullName);

        // 3. Refresh token rotation
        var refreshResponse = await _client.PostAsJsonAsync("/api/v1/auth/refresh",
            new RefreshTokenRequest(regAuth.RefreshToken));
        Assert.Equal(HttpStatusCode.OK, refreshResponse.StatusCode);
        var rotated = await refreshResponse.Content.ReadFromJsonAsync<AuthResponse>();
        Assert.NotNull(rotated);
        Assert.NotEqual(regAuth.RefreshToken, rotated!.RefreshToken);

        // 4. Reusing the old revoked refresh token must return 401 and revoke the new one too
        var reuseResponse = await _client.PostAsJsonAsync("/api/v1/auth/refresh",
            new RefreshTokenRequest(regAuth.RefreshToken));
        Assert.Equal(HttpStatusCode.Unauthorized, reuseResponse.StatusCode);

        var afterReuseResponse = await _client.PostAsJsonAsync("/api/v1/auth/refresh",
            new RefreshTokenRequest(rotated.RefreshToken));
        Assert.Equal(HttpStatusCode.Unauthorized, afterReuseResponse.StatusCode);

        // 5. Login again, update preferences, then delete account
        var loginResponse = await _client.PostAsJsonAsync("/api/v1/auth/login",
            new LoginRequest(email, "CairoPass1"));
        Assert.Equal(HttpStatusCode.OK, loginResponse.StatusCode);
        var loginAuth = await loginResponse.Content.ReadFromJsonAsync<AuthResponse>();

        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", loginAuth!.AccessToken);

        var prefResponse = await _client.PatchAsJsonAsync("/api/v1/account/preferences",
            new UpdatePreferencesRequest("Sara Mahmoud", "en", "Zamalek"));
        Assert.Equal(HttpStatusCode.OK, prefResponse.StatusCode);

        var deleteReq = new HttpRequestMessage(HttpMethod.Delete, "/api/v1/account")
        {
            Content = JsonContent.Create(new DeleteAccountRequest("CairoPass1"))
        };
        var deleteResponse = await _client.SendAsync(deleteReq);
        Assert.Equal(HttpStatusCode.NoContent, deleteResponse.StatusCode);

        // 6. Existing JWT must immediately be rejected by OnTokenValidated
        var meAfterDelete = await _client.GetAsync("/api/v1/account/me");
        Assert.Equal(HttpStatusCode.Unauthorized, meAfterDelete.StatusCode);

        // 7. Same email can cleanly re-register because deleted account was anonymized
        _client.DefaultRequestHeaders.Authorization = null;
        var reRegResponse = await _client.PostAsJsonAsync("/api/v1/auth/register/patient",
            new RegisterPatientRequest("سارة محمود", email, "CairoPass2", "ar", "المعادي"));
        Assert.Equal(HttpStatusCode.Created, reRegResponse.StatusCode);
    }

    [Fact]
    public async Task AuthEndpoint_EnforcesRateLimit_Returns429On11thRequest()
    {
        HttpStatusCode lastStatus = HttpStatusCode.OK;
        for (var i = 0; i < 11; i++)
        {
            var response = await _client.PostAsJsonAsync("/api/v1/auth/login",
                new LoginRequest("nobody@example.com", "WrongPass1"));
            lastStatus = response.StatusCode;
        }

        Assert.Equal(HttpStatusCode.TooManyRequests, lastStatus);
    }

    [Fact]
    public async Task PrivacyPolicy_ReturnsArabicAndEnglish()
    {
        var arResp = await _client.GetAsync("/api/v1/legal/privacy-policy?lang=ar");
        Assert.Equal(HttpStatusCode.OK, arResp.StatusCode);
        var arPolicy = await arResp.Content.ReadFromJsonAsync<PrivacyPolicyDto>();
        Assert.Equal("ar", arPolicy!.Locale);
        Assert.Contains("الخصوصية", arPolicy.Title);

        var enResp = await _client.GetAsync("/api/v1/legal/privacy-policy?lang=en");
        Assert.Equal(HttpStatusCode.OK, enResp.StatusCode);
        var enPolicy = await enResp.Content.ReadFromJsonAsync<PrivacyPolicyDto>();
        Assert.Equal("en", enPolicy!.Locale);
        Assert.Contains("Privacy", enPolicy.Title);
    }
}
