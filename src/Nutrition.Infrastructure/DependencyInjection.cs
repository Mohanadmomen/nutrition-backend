using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Nutrition.Application.Common.Interfaces;
using Nutrition.Application.Common.Options;
using Nutrition.Infrastructure.Auditing;
using Nutrition.Infrastructure.BackgroundJobs;
using Nutrition.Infrastructure.Identity;
using Nutrition.Infrastructure.Notifications;
using Nutrition.Infrastructure.Persistence;
using Nutrition.Infrastructure.Storage;
using Nutrition.Infrastructure.Time;

namespace Nutrition.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.Configure<JwtOptions>(configuration.GetSection(JwtOptions.SectionName));
        services.Configure<FileStorageOptions>(configuration.GetSection(FileStorageOptions.SectionName));
        services.Configure<CommissionOptions>(configuration.GetSection(CommissionOptions.SectionName));
        services.Configure<ManualPaymentOptions>(configuration.GetSection(ManualPaymentOptions.SectionName));
        services.Configure<FcmOptions>(configuration.GetSection(FcmOptions.SectionName));

        services.AddDbContext<AppDbContext>((sp, options) =>
        {
            var effectiveConfiguration = sp.GetService<IConfiguration>() ?? configuration;
            var connectionString = effectiveConfiguration.GetConnectionString("DefaultConnection");
            if (string.IsNullOrWhiteSpace(connectionString))
            {
                throw new InvalidOperationException("Connection string 'DefaultConnection' is missing.");
            }

            options.UseSqlServer(connectionString, sqlOptions =>
            {
                sqlOptions.UseNetTopologySuite();
                sqlOptions.MigrationsAssembly(typeof(AppDbContext).Assembly.FullName);
            });
        });

        services.AddScoped<IAppDbContext>(sp => sp.GetRequiredService<AppDbContext>());

        services.AddIdentityCore<AppUser>(options =>
            {
                options.User.RequireUniqueEmail = true;
                options.Password.RequireDigit = true;
                options.Password.RequireLowercase = true;
                options.Password.RequireUppercase = true;
                options.Password.RequireNonAlphanumeric = false;
                options.Password.RequiredLength = 8;
                options.Lockout.MaxFailedAccessAttempts = 5;
                options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
            })
            .AddRoles<AppRole>()
            .AddEntityFrameworkStores<AppDbContext>();

        services.AddSingleton<IClock, SystemClock>();
        services.AddScoped<ITokenService, JwtTokenService>();
        services.AddScoped<IIdentityAuthStore, IdentityAuthStore>();
        services.AddScoped<IFileStorageService, LocalPrivateFileStorageService>();
        services.AddScoped<IAuditLogger, AdminAuditLogger>();
        services.AddScoped<IPushNotificationService, FcmPushNotificationService>();
        services.AddSingleton<HoldExpirationWorker>();
        services.AddHostedService(sp => sp.GetRequiredService<HoldExpirationWorker>());

        return services;
    }
}
