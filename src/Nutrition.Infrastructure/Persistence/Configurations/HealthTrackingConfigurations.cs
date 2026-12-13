using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Nutrition.Domain.Entities;
using Nutrition.Infrastructure.Identity;

namespace Nutrition.Infrastructure.Persistence.Configurations;

public sealed class WeightLogConfiguration : IEntityTypeConfiguration<WeightLog>
{
    public void Configure(EntityTypeBuilder<WeightLog> builder)
    {
        builder.ToTable("WeightLogs", t =>
        {
            t.HasCheckConstraint("CK_WeightLogs_WeightKg", "[WeightKg] BETWEEN 20 AND 350");
        });

        builder.HasKey(x => x.Id);
        builder.Property(x => x.WeightKg).HasColumnType("decimal(5,2)").IsRequired();
        builder.Property(x => x.LoggedAtUtc).HasColumnType("datetime2(7)").IsRequired();
        builder.Property(x => x.Note).HasColumnType("nvarchar(300)");

        builder.HasIndex(x => new { x.PatientId, x.LoggedAtUtc })
            .IsDescending(false, true)
            .HasDatabaseName("IX_WeightLogs_Patient_Logged");

        builder.HasOne<AppUser>()
            .WithMany()
            .HasForeignKey(x => x.PatientId)
            .OnDelete(DeleteBehavior.NoAction);
    }
}

public sealed class WaterGoalConfiguration : IEntityTypeConfiguration<WaterGoal>
{
    public void Configure(EntityTypeBuilder<WaterGoal> builder)
    {
        builder.ToTable("WaterGoals", t =>
        {
            t.HasCheckConstraint("CK_WaterGoals_DailyTargetMl", "[DailyTargetMl] BETWEEN 500 AND 8000");
            t.HasCheckConstraint("CK_WaterGoals_Interval", "[ReminderIntervalMinutes] BETWEEN 30 AND 360");
        });

        builder.HasKey(x => x.PatientId);
        builder.Property(x => x.DailyTargetMl).HasDefaultValue(2500).IsRequired();
        builder.Property(x => x.ReminderEnabled).HasDefaultValue(true).IsRequired();
        builder.Property(x => x.ReminderIntervalMinutes).HasDefaultValue(120).IsRequired();
        builder.Property(x => x.UpdatedAtUtc).HasColumnType("datetime2(7)").IsRequired();

        builder.HasOne<AppUser>()
            .WithOne()
            .HasForeignKey<WaterGoal>(x => x.PatientId)
            .OnDelete(DeleteBehavior.NoAction);
    }
}

public sealed class WaterLogConfiguration : IEntityTypeConfiguration<WaterLog>
{
    public void Configure(EntityTypeBuilder<WaterLog> builder)
    {
        builder.ToTable("WaterLogs", t =>
        {
            t.HasCheckConstraint("CK_WaterLogs_AmountMl", "[AmountMl] BETWEEN 50 AND 2000");
        });

        builder.HasKey(x => x.Id);
        builder.Property(x => x.AmountMl).IsRequired();
        builder.Property(x => x.LoggedAtUtc).HasColumnType("datetime2(7)").IsRequired();

        builder.HasIndex(x => new { x.PatientId, x.LoggedAtUtc })
            .IsDescending(false, true)
            .HasDatabaseName("IX_WaterLogs_Patient_Logged");

        builder.HasOne<AppUser>()
            .WithMany()
            .HasForeignKey(x => x.PatientId)
            .OnDelete(DeleteBehavior.NoAction);
    }
}

public sealed class MealLogConfiguration : IEntityTypeConfiguration<MealLog>
{
    public void Configure(EntityTypeBuilder<MealLog> builder)
    {
        builder.ToTable("MealLogs", t =>
        {
            t.HasCheckConstraint("CK_MealLogs_MealType", "[MealType] BETWEEN 1 AND 4");
        });

        builder.HasKey(x => x.Id);
        builder.Property(x => x.MealType).HasColumnType("tinyint").IsRequired();
        builder.Property(x => x.Description).HasColumnType("nvarchar(500)").IsRequired();
        builder.Property(x => x.LoggedAtUtc).HasColumnType("datetime2(7)").IsRequired();

        builder.HasIndex(x => new { x.PatientId, x.LoggedAtUtc })
            .IsDescending(false, true)
            .HasDatabaseName("IX_MealLogs_Patient_Logged");

        builder.HasOne<AppUser>()
            .WithMany()
            .HasForeignKey(x => x.PatientId)
            .OnDelete(DeleteBehavior.NoAction);
    }
}
