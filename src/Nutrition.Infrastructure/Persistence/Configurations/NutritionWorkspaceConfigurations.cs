using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Nutrition.Domain.Entities;
using Nutrition.Infrastructure.Identity;

namespace Nutrition.Infrastructure.Persistence.Configurations;

public sealed class PatientHealthProfileConfiguration : IEntityTypeConfiguration<PatientHealthProfile>
{
    public void Configure(EntityTypeBuilder<PatientHealthProfile> builder)
    {
        builder.ToTable("PatientHealthProfiles");
        builder.HasKey(x => x.PatientId);
        builder.Property(x => x.HeightCm).HasColumnType("decimal(5,2)");
        builder.Property(x => x.StartingWeightKg).HasColumnType("decimal(5,2)");
        builder.Property(x => x.TargetWeightKg).HasColumnType("decimal(5,2)");
        builder.Property(x => x.DailyCalorieTarget).HasDefaultValue(1950).IsRequired();
        builder.Property(x => x.ProteinTargetG).HasDefaultValue(140).IsRequired();
        builder.Property(x => x.CarbsTargetG).HasDefaultValue(200).IsRequired();
        builder.Property(x => x.FatTargetG).HasDefaultValue(60).IsRequired();
        builder.Property(x => x.GoalSummary).HasColumnType("nvarchar(200)");
        builder.Property(x => x.Allergies).HasColumnType("nvarchar(500)");
        builder.Property(x => x.MedicalNotes).HasColumnType("nvarchar(1000)");
        builder.Property(x => x.UpdatedAtUtc).HasColumnType("datetime2(7)").IsRequired();

        builder.HasOne<AppUser>()
            .WithOne()
            .HasForeignKey<PatientHealthProfile>(x => x.PatientId)
            .OnDelete(DeleteBehavior.NoAction);
    }
}

public sealed class BookingDietPlanConfiguration : IEntityTypeConfiguration<BookingDietPlan>
{
    public void Configure(EntityTypeBuilder<BookingDietPlan> builder)
    {
        builder.ToTable("BookingDietPlans");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Title).HasColumnType("nvarchar(200)").IsRequired();
        builder.Property(x => x.DailyCalorieTarget).IsRequired();
        builder.Property(x => x.ProteinTargetG).IsRequired();
        builder.Property(x => x.WaterTargetMl).HasDefaultValue(2500).IsRequired();
        builder.Property(x => x.Notes).HasColumnType("nvarchar(2000)");
        builder.Property(x => x.CreatedAtUtc).HasColumnType("datetime2(7)").IsRequired();
        builder.Property(x => x.UpdatedAtUtc).HasColumnType("datetime2(7)").IsRequired();

        builder.HasIndex(x => x.BookingId).IsUnique().HasDatabaseName("UX_BookingDietPlans_Booking");

        builder.HasOne<Booking>()
            .WithMany()
            .HasForeignKey(x => x.BookingId)
            .OnDelete(DeleteBehavior.NoAction);

        builder.HasOne<StoredFile>()
            .WithMany()
            .HasForeignKey(x => x.PdfFileId)
            .OnDelete(DeleteBehavior.NoAction);
    }
}

public sealed class BookingMessageConfiguration : IEntityTypeConfiguration<BookingMessage>
{
    public void Configure(EntityTypeBuilder<BookingMessage> builder)
    {
        builder.ToTable("BookingMessages");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.SenderRole).HasColumnType("nvarchar(30)").IsRequired();
        builder.Property(x => x.SenderName).HasColumnType("nvarchar(150)").IsRequired();
        builder.Property(x => x.Body).HasColumnType("nvarchar(1000)").IsRequired();
        builder.Property(x => x.CreatedAtUtc).HasColumnType("datetime2(7)").IsRequired();

        builder.HasIndex(x => new { x.BookingId, x.CreatedAtUtc }).HasDatabaseName("IX_BookingMessages_Booking_Created");

        builder.HasOne<Booking>()
            .WithMany()
            .HasForeignKey(x => x.BookingId)
            .OnDelete(DeleteBehavior.NoAction);

        builder.HasOne<AppUser>()
            .WithMany()
            .HasForeignKey(x => x.SenderUserId)
            .OnDelete(DeleteBehavior.NoAction);
    }
}

public sealed class RestaurantMenuItemConfiguration : IEntityTypeConfiguration<RestaurantMenuItem>
{
    public void Configure(EntityTypeBuilder<RestaurantMenuItem> builder)
    {
        builder.ToTable("RestaurantMenuItems");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.NameEn).HasColumnType("nvarchar(150)").IsRequired();
        builder.Property(x => x.NameAr).HasColumnType("nvarchar(150)").IsRequired();
        builder.Property(x => x.PriceEgp).HasColumnType("decimal(10,2)").IsRequired();
        builder.Property(x => x.IsActive).HasDefaultValue(true).IsRequired();

        builder.HasIndex(x => new { x.RestaurantId, x.IsActive }).HasDatabaseName("IX_RestaurantMenuItems_Restaurant");

        builder.HasOne<Restaurant>()
            .WithMany()
            .HasForeignKey(x => x.RestaurantId)
            .OnDelete(DeleteBehavior.NoAction);
    }
}

public sealed class PatientFavoriteDoctorConfiguration : IEntityTypeConfiguration<PatientFavoriteDoctor>
{
    public void Configure(EntityTypeBuilder<PatientFavoriteDoctor> builder)
    {
        builder.ToTable("PatientFavoriteDoctors");
        builder.HasKey(x => new { x.PatientId, x.DoctorId });
        builder.Property(x => x.CreatedAtUtc).HasColumnType("datetime2(7)").IsRequired();

        builder.HasOne<AppUser>()
            .WithMany()
            .HasForeignKey(x => x.PatientId)
            .OnDelete(DeleteBehavior.NoAction);

        builder.HasOne<DoctorProfile>()
            .WithMany()
            .HasForeignKey(x => x.DoctorId)
            .OnDelete(DeleteBehavior.NoAction);
    }
}
