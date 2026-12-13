using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Nutrition.Domain.Entities;
using Nutrition.Domain.Enums;
using Nutrition.Infrastructure.Identity;

namespace Nutrition.Infrastructure.Persistence.Configurations;

public sealed class DoctorProfileConfiguration : IEntityTypeConfiguration<DoctorProfile>
{
    public void Configure(EntityTypeBuilder<DoctorProfile> builder)
    {
        builder.ToTable("DoctorProfiles", t =>
        {
            t.HasCheckConstraint("CK_DoctorProfiles_SessionPriceEgp", "[SessionPriceEgp] > 0");
            t.HasCheckConstraint("CK_DoctorProfiles_SessionDuration", "[SessionDurationMinutes] BETWEEN 15 AND 180");
            t.HasCheckConstraint("CK_DoctorProfiles_ApprovalStatus", "[ApprovalStatus] IN (0, 1, 2)");
            t.HasCheckConstraint("CK_DoctorProfiles_ReviewCount", "[ReviewCount] >= 0");
        });

        builder.HasKey(x => x.UserId);

        builder.Property(x => x.Specialty)
            .HasColumnType("nvarchar(120)")
            .IsRequired();

        builder.Property(x => x.Bio)
            .HasColumnType("nvarchar(2000)");

        builder.Property(x => x.SessionPriceEgp)
            .HasColumnType("decimal(18,2)")
            .IsRequired();

        builder.Property(x => x.SessionDurationMinutes)
            .HasDefaultValue(45)
            .IsRequired();

        builder.Property(x => x.LicenseNumber)
            .HasColumnType("nvarchar(100)")
            .IsRequired();

        builder.Property(x => x.ApprovalStatus)
            .HasColumnType("tinyint")
            .HasDefaultValue(ApprovalStatus.Pending)
            .IsRequired();

        builder.Property(x => x.RejectionReason)
            .HasColumnType("nvarchar(500)");

        builder.Property(x => x.ApprovedAtUtc)
            .HasColumnType("datetime2(7)");

        builder.Property(x => x.AverageRating)
            .HasColumnType("decimal(3,2)")
            .HasDefaultValue(0m)
            .IsRequired();

        builder.Property(x => x.ReviewCount)
            .HasDefaultValue(0)
            .IsRequired();

        builder.Property(x => x.UpdatedAtUtc)
            .HasColumnType("datetime2(7)")
            .IsRequired();

        builder.HasIndex(x => new { x.ApprovalStatus, x.Specialty, x.SessionPriceEgp })
            .HasDatabaseName("IX_DoctorProfiles_Directory");

        builder.HasIndex(x => new { x.ApprovalStatus, x.AverageRating })
            .IsDescending(false, true)
            .HasDatabaseName("IX_DoctorProfiles_Rating");

        builder.HasOne<AppUser>()
            .WithOne()
            .HasForeignKey<DoctorProfile>(x => x.UserId)
            .OnDelete(DeleteBehavior.NoAction);

        builder.HasOne<StoredFile>()
            .WithMany()
            .HasForeignKey(x => x.LicenseFileId)
            .OnDelete(DeleteBehavior.NoAction);

        builder.HasOne<StoredFile>()
            .WithMany()
            .HasForeignKey(x => x.AvatarFileId)
            .OnDelete(DeleteBehavior.NoAction);

        builder.HasOne<AppUser>()
            .WithMany()
            .HasForeignKey(x => x.ApprovedByAdminId)
            .OnDelete(DeleteBehavior.NoAction);
    }
}
