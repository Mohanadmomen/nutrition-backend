using Microsoft.EntityFrameworkCore;
using Nutrition.Domain.Entities;

namespace Nutrition.Application.Common.Interfaces;

public interface IAppDbContext
{
    DbSet<RefreshToken> RefreshTokens { get; }
    DbSet<SystemSetting> SystemSettings { get; }
    DbSet<StoredFile> StoredFiles { get; }
    DbSet<DoctorProfile> DoctorProfiles { get; }
    DbSet<RestaurantOwnerProfile> RestaurantOwnerProfiles { get; }
    DbSet<DoctorAvailabilitySlot> DoctorAvailabilitySlots { get; }
    DbSet<Booking> Bookings { get; }
    DbSet<ManualPayment> ManualPayments { get; }
    DbSet<LedgerEntry> LedgerEntries { get; }
    DbSet<DoctorReview> DoctorReviews { get; }
    DbSet<AdminAuditLog> AdminAuditLogs { get; }
    DbSet<Restaurant> Restaurants { get; }
    DbSet<RestaurantOffer> RestaurantOffers { get; }
    DbSet<WeightLog> WeightLogs { get; }
    DbSet<WaterGoal> WaterGoals { get; }
    DbSet<WaterLog> WaterLogs { get; }
    DbSet<MealLog> MealLogs { get; }
    DbSet<PatientHealthProfile> PatientHealthProfiles { get; }
    DbSet<BookingDietPlan> BookingDietPlans { get; }
    DbSet<BookingMessage> BookingMessages { get; }
    DbSet<RestaurantMenuItem> RestaurantMenuItems { get; }
    DbSet<PatientFavoriteDoctor> PatientFavoriteDoctors { get; }
    DbSet<DevicePushToken> DevicePushTokens { get; }
    DbSet<NotificationLog> NotificationLogs { get; }

    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
