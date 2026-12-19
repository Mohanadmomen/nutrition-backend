using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Nutrition.Application.Auth;
using Nutrition.Application.Common.Models;
using Nutrition.Application.Restaurants;
using Nutrition.Infrastructure.Persistence;
using Xunit;

namespace Nutrition.IntegrationTests.Restaurants;

[Collection("SqlServerIntegration")]
public sealed class SpatialAndOwnershipTests : IAsyncLifetime
{
    private readonly string _dbName = $"NutritionRestaurantsTest_{Guid.NewGuid():N}";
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
                builder.UseSetting("SeedAdmin:Email", "admin.food@nutrition.eg");
                builder.UseSetting("SeedAdmin:Password", "AdminPass2026!");
                builder.UseSetting("SeedSampleData", "false");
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
    public async Task SpatialQuery_OrdersCairoRestaurantsByDistance_AndEnforcesOwnershipAndOfferDates()
    {
        var adminClient = _factory.CreateClient();
        var owner1Client = _factory.CreateClient();
        var owner2Client = _factory.CreateClient();
        var publicClient = _factory.CreateClient();

        // 1. Admin login
        var adminAuth = (await (await adminClient.PostAsJsonAsync("/api/v1/auth/login",
            new LoginRequest("admin.food@nutrition.eg", "AdminPass2026!"))).Content.ReadFromJsonAsync<AuthResponse>())!;
        adminClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", adminAuth.AccessToken);

        // 2. Seed two Cairo restaurants: Maadi (29.9602, 31.2569) and Zamalek (30.0609, 31.2197)
        var maadi = (await (await adminClient.PostAsJsonAsync("/api/v1/admin/restaurants",
            new UpsertRestaurantRequest("Green Bowl Maadi", "جرين بول المعادي", "Fresh salads", "سلطات طازجة",
                "Maadi", "Road 9, Maadi", 29.9602, 31.2569, "01001112222")))
            .Content.ReadFromJsonAsync<RestaurantListItemDto>())!;

        var zamalek = (await (await adminClient.PostAsJsonAsync("/api/v1/admin/restaurants",
            new UpsertRestaurantRequest("Nile Greens Zamalek", "نايل جرينز الزمالك", "Healthy bowls", "وجبات صحية",
                "Zamalek", "26th of July St", 30.0609, 31.2197, "01003334444")))
            .Content.ReadFromJsonAsync<RestaurantListItemDto>())!;

        // 3. Query near Maadi (29.9610, 31.2580) -> Maadi MUST return first with distance < 500m, Zamalek > 10km!
        var nearby = await publicClient.GetFromJsonAsync<PagedResult<RestaurantListItemDto>>(
            "/api/v1/restaurants/nearby?lat=29.9610&lng=31.2580");
        Assert.NotNull(nearby);
        Assert.Equal(2, nearby!.Items.Count);
        Assert.Equal(maadi.Id, nearby.Items[0].Id);
        Assert.True(nearby.Items[0].DistanceMeters < 500);
        Assert.Equal(zamalek.Id, nearby.Items[1].Id);
        Assert.True(nearby.Items[1].DistanceMeters > 10000);

        // 4. Fallback areas list returns Maadi & Zamalek
        var areas = await publicClient.GetFromJsonAsync<List<string>>("/api/v1/restaurants/areas");
        Assert.Equal(["Maadi", "Zamalek"], areas);

        // 5. Add 1 active offer + 1 expired offer -> only active offer appears in detail
        var now = DateTime.UtcNow;
        await adminClient.PostAsJsonAsync("/api/v1/admin/offers", new UpsertOfferRequest(
            maadi.Id, "20% Off Protein Bowls", "خصم 20% على أطباق البروتين", null, null, "20% OFF",
            now.AddDays(-1), now.AddDays(5)));

        await adminClient.PostAsJsonAsync("/api/v1/admin/offers", new UpsertOfferRequest(
            maadi.Id, "Expired Offer", "عرض منتهي", null, null, "50% OFF",
            now.AddDays(-10), now.AddDays(-2)));

        var detail = await publicClient.GetFromJsonAsync<RestaurantDetailDto>($"/api/v1/restaurants/{maadi.Id}");
        Assert.Single(detail!.ActiveOffers);
        Assert.Equal("20% Off Protein Bowls", detail.ActiveOffers[0].TitleEn);

        // 6. Owner isolation: Owner 2 cannot edit Owner 1's restaurant (403 Forbidden)
        var owner1Id = await (await publicClient.PostAsJsonAsync("/api/v1/auth/register/restaurant-owner",
            new RegisterOwnerRequest("Owner One", "owner1@example.com", "OwnerPass1", "Owner 1", "0101"))).Content.ReadFromJsonAsync<Guid>();
        var owner2Id = await (await publicClient.PostAsJsonAsync("/api/v1/auth/register/restaurant-owner",
            new RegisterOwnerRequest("Owner Two", "owner2@example.com", "OwnerPass1", "Owner 2", "0102"))).Content.ReadFromJsonAsync<Guid>();

        await adminClient.PostAsync($"/api/v1/admin/owners/{owner1Id}/approve", null);
        await adminClient.PostAsync($"/api/v1/admin/owners/{owner2Id}/approve", null);

        var o1Auth = (await (await owner1Client.PostAsJsonAsync("/api/v1/auth/login",
            new LoginRequest("owner1@example.com", "OwnerPass1"))).Content.ReadFromJsonAsync<AuthResponse>())!;
        var o2Auth = (await (await owner2Client.PostAsJsonAsync("/api/v1/auth/login",
            new LoginRequest("owner2@example.com", "OwnerPass1"))).Content.ReadFromJsonAsync<AuthResponse>())!;

        owner1Client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", o1Auth.AccessToken);
        owner2Client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", o2Auth.AccessToken);

        var o1Rest = (await (await owner1Client.PostAsJsonAsync("/api/v1/owner/restaurants",
            new UpsertRestaurantRequest("Owner1 Cafe", "كافيه 1", null, null, "New Cairo", "5th Settlement", 30.0074, 31.4913, null)))
            .Content.ReadFromJsonAsync<RestaurantListItemDto>())!;

        var crossEdit = await owner2Client.PutAsJsonAsync($"/api/v1/owner/restaurants/{o1Rest.Id}",
            new UpsertRestaurantRequest("Hijacked", "مخترق", null, null, "New Cairo", "5th Settlement", 30.0074, 31.4913, null));
        Assert.Equal(HttpStatusCode.Forbidden, crossEdit.StatusCode);
    }
}
