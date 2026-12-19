using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Nutrition.Infrastructure;
using Nutrition.Infrastructure.Persistence;
using Xunit;

namespace Nutrition.UnitTests.Infrastructure;

public sealed class DependencyInjectionTests
{
    [Fact]
    public void AddInfrastructure_DoesNotThrowWhenConnectionStringMissing_AndUsesLaterRegisteredConfiguration()
    {
        const string overrideConnectionString =
            "Server=.\\SQLEXPRESS;Database=LazyOverrideDb;Trusted_Connection=True;TrustServerCertificate=True;";

        var initialConfig = BuildConfig(connectionString: null);
        var overrideConfig = BuildConfig(overrideConnectionString);

        var services = new ServiceCollection();
        services.AddInfrastructure(initialConfig);
        services.AddSingleton<IConfiguration>(overrideConfig);

        using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        AssertConnectionStringMatches(db, overrideConnectionString);
    }

    [Fact]
    public void AddInfrastructure_PrefersLaterRegisteredConfigurationOverInitialConfiguration()
    {
        const string earlierConnectionString =
            "Server=.\\SQLEXPRESS;Database=NutritionDb;Trusted_Connection=True;TrustServerCertificate=True;";
        const string overrideConnectionString =
            "Server=.\\SQLEXPRESS;Database=IsolatedTestDb;Trusted_Connection=True;TrustServerCertificate=True;";

        var initialConfig = BuildConfig(earlierConnectionString);
        var overrideConfig = BuildConfig(overrideConnectionString);

        var services = new ServiceCollection();
        services.AddInfrastructure(initialConfig);
        services.AddSingleton<IConfiguration>(overrideConfig);

        using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        AssertConnectionStringMatches(db, overrideConnectionString);
        Assert.DoesNotContain("NutritionDb", db.Database.GetConnectionString()!, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void AddInfrastructure_WithoutRegisteredConfigurationService_UsesConfigurationArgument()
    {
        const string connectionString =
            "Server=.\\SQLEXPRESS;Database=StandaloneConfigDb;Trusted_Connection=True;TrustServerCertificate=True;";

        var config = BuildConfig(connectionString);
        var services = new ServiceCollection();
        services.AddInfrastructure(config);

        using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        AssertConnectionStringMatches(db, connectionString);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void AddInfrastructure_MissingOrWhitespaceDefaultConnection_ThrowsOnAppDbContextResolution(
        string? connectionString)
    {
        var config = BuildConfig(connectionString);
        var services = new ServiceCollection();
        services.AddInfrastructure(config);

        using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();

        var ex = Assert.Throws<InvalidOperationException>(() =>
            scope.ServiceProvider.GetRequiredService<AppDbContext>());

        Assert.Equal("Connection string 'DefaultConnection' is missing.", ex.Message);
    }

    private static void AssertConnectionStringMatches(AppDbContext db, string expectedConnectionString)
    {
        var actualConnectionString = db.Database.GetConnectionString();
        Assert.False(string.IsNullOrWhiteSpace(actualConnectionString));

        var expected = new SqlConnectionStringBuilder(expectedConnectionString);
        var actual = new SqlConnectionStringBuilder(actualConnectionString);

        Assert.Equal(expected.DataSource, actual.DataSource);
        Assert.Equal(expected.InitialCatalog, actual.InitialCatalog);
        Assert.Equal(expected.IntegratedSecurity, actual.IntegratedSecurity);
        Assert.Equal(expected.TrustServerCertificate, actual.TrustServerCertificate);
        Assert.Equal(expected.InitialCatalog, db.Database.GetDbConnection().Database);
    }

    private static IConfiguration BuildConfig(string? connectionString)
    {
        var values = new Dictionary<string, string?>();
        if (connectionString is not null)
        {
            values["ConnectionStrings:DefaultConnection"] = connectionString;
        }

        return new ConfigurationBuilder()
            .AddInMemoryCollection(values)
            .Build();
    }
}
