using FluentValidation;
using Microsoft.Extensions.DependencyInjection;
using Nutrition.Application.Admin;
using Nutrition.Application.Auth;
using Nutrition.Application.Bookings;
using Nutrition.Application.Doctors;
using Nutrition.Application.Files;
using Nutrition.Application.HealthTracking;
using Nutrition.Application.Ledger;
using Nutrition.Application.Legal;
using Nutrition.Application.Notifications;
using Nutrition.Application.Payments;
using Nutrition.Application.Restaurants;

namespace Nutrition.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddValidatorsFromAssembly(typeof(DependencyInjection).Assembly);
        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<IFileService, FileService>();
        services.AddScoped<IDoctorDirectoryService, DoctorDirectoryService>();
        services.AddScoped<IDoctorProfileService, DoctorProfileService>();
        services.AddScoped<IDoctorSlotService, DoctorSlotService>();
        services.AddScoped<IBookingService, BookingService>();
        services.AddScoped<IBookingWorkspaceService, BookingWorkspaceService>();
        services.AddScoped<IManualPaymentService, ManualPaymentService>();
        services.AddScoped<IDoctorBookingService, DoctorBookingService>();
        services.AddScoped<IReviewService, ReviewService>();
        services.AddScoped<ILedgerQueryService, LedgerQueryService>();
        services.AddScoped<IAdminService, AdminService>();
        services.AddScoped<IRestaurantService, RestaurantService>();
        services.AddScoped<IHealthTrackingService, HealthTrackingService>();
        services.AddScoped<INotificationService, NotificationService>();
        services.AddSingleton<IPrivacyPolicyService, PrivacyPolicyService>();
        return services;
    }
}
