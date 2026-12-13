using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Nutrition.Domain.Entities;
using Nutrition.Domain.Enums;
using Nutrition.Infrastructure.Identity;

namespace Nutrition.Infrastructure.Persistence.Configurations;

public sealed class RestaurantOwnerProfileConfiguration : IEntityTypeConfiguration<RestaurantOwnerProfile>
{
    public void Configure(EntityTypeBuilder<RestaurantOwnerProfile> builder)
    {
        builder.ToTable("RestaurantOwnerProfiles", t =>
        {
            t.HasCheckConstraint("CK_RestaurantOwnerProfiles_ApprovalStatus", "[ApprovalStatus] IN (0, 1, 2)");
        });

        builder.HasKey(x => x.UserId);

        builder.Property(x => x.BusinessContactName).HasColumnType("nvarchar(150)").IsRequired();
        builder.Property(x => x.BusinessPhone).HasColumnType("nvarchar(30)");
        builder.Property(x => x.ApprovalStatus)
            .HasColumnType("tinyint")
            .HasDefaultValue(ApprovalStatus.Pending)
            .IsRequired();
        builder.Property(x => x.RejectionReason).HasColumnType("nvarchar(500)");
        builder.Property(x => x.ApprovedAtUtc).HasColumnType("datetime2(7)");
        builder.Property(x => x.UpdatedAtUtc).HasColumnType("datetime2(7)").IsRequired();

        builder.HasIndex(x => new { x.ApprovalStatus, x.UpdatedAtUtc })
            .IsDescending(false, true)
            .HasDatabaseName("IX_RestaurantOwnerProfiles_Status");

        builder.HasOne<AppUser>()
            .WithOne()
            .HasForeignKey<RestaurantOwnerProfile>(x => x.UserId)
            .OnDelete(DeleteBehavior.NoAction);

        builder.HasOne<AppUser>()
            .WithMany()
            .HasForeignKey(x => x.ApprovedByAdminId)
            .OnDelete(DeleteBehavior.NoAction);
    }
}
