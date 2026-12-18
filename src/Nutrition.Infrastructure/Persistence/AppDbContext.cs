using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Nutrition.Application.Common.Interfaces;
using Nutrition.Domain.Entities;
using Nutrition.Infrastructure.Identity;

namespace Nutrition.Infrastructure.Persistence;

public sealed class AppDbContext
    : IdentityDbContext<AppUser, AppRole, Guid>, IAppDbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options)
    {
    }

    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();
    public DbSet<SystemSetting> SystemSettings => Set<SystemSetting>();
    public DbSet<StoredFile> StoredFiles => Set<StoredFile>();
    public DbSet<DoctorProfile> DoctorProfiles => Set<DoctorProfile>();
    public DbSet<RestaurantOwnerProfile> RestaurantOwnerProfiles => Set<RestaurantOwnerProfile>();
    public DbSet<DoctorAvailabilitySlot> DoctorAvailabilitySlots => Set<DoctorAvailabilitySlot>();
    public DbSet<Booking> Bookings => Set<Booking>();
    public DbSet<ManualPayment> ManualPayments => Set<ManualPayment>();
    public DbSet<LedgerEntry> LedgerEntries => Set<LedgerEntry>();
    public DbSet<DoctorReview> DoctorReviews => Set<DoctorReview>();
    public DbSet<AdminAuditLog> AdminAuditLogs => Set<AdminAuditLog>();
    public DbSet<Restaurant> Restaurants => Set<Restaurant>();
    public DbSet<RestaurantOffer> RestaurantOffers => Set<RestaurantOffer>();
    public DbSet<WeightLog> WeightLogs => Set<WeightLog>();
    public DbSet<WaterGoal> WaterGoals => Set<WaterGoal>();
    public DbSet<WaterLog> WaterLogs => Set<WaterLog>();
    public DbSet<MealLog> MealLogs => Set<MealLog>();
    public DbSet<PatientHealthProfile> PatientHealthProfiles => Set<PatientHealthProfile>();
    public DbSet<BookingDietPlan> BookingDietPlans => Set<BookingDietPlan>();
    public DbSet<BookingMessage> BookingMessages => Set<BookingMessage>();
    public DbSet<RestaurantMenuItem> RestaurantMenuItems => Set<RestaurantMenuItem>();
    public DbSet<PatientFavoriteDoctor> PatientFavoriteDoctors => Set<PatientFavoriteDoctor>();
    public DbSet<DevicePushToken> DevicePushTokens => Set<DevicePushToken>();
    public DbSet<NotificationLog> NotificationLogs => Set<NotificationLog>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);
        builder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);
    }
}
