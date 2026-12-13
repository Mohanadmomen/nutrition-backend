using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Nutrition.Domain.Entities;
using Nutrition.Domain.Enums;
using Nutrition.Infrastructure.Identity;

namespace Nutrition.Infrastructure.Persistence.Configurations;

public sealed class RestaurantConfiguration : IEntityTypeConfiguration<Restaurant>
{
    public void Configure(EntityTypeBuilder<Restaurant> builder)
    {
        builder.ToTable("Restaurants", t =>
        {
            t.HasCheckConstraint("CK_Restaurants_ApprovalStatus", "[ApprovalStatus] IN (0, 1, 2)");
        });

        builder.HasKey(x => x.Id);

        builder.Property(x => x.NameEn).HasColumnType("nvarchar(150)").IsRequired();
        builder.Property(x => x.NameAr).HasColumnType("nvarchar(150)").IsRequired();
        builder.Property(x => x.DescriptionEn).HasColumnType("nvarchar(1000)");
        builder.Property(x => x.DescriptionAr).HasColumnType("nvarchar(1000)");
        builder.Property(x => x.CityArea).HasColumnType("nvarchar(100)").IsRequired();
        builder.Property(x => x.AddressLine).HasColumnType("nvarchar(300)").IsRequired();
        builder.Property(x => x.Location).HasColumnType("geography").IsRequired();
        builder.Property(x => x.Phone).HasColumnType("nvarchar(30)");
        builder.Property(x => x.ApprovalStatus)
            .HasColumnType("tinyint")
            .HasDefaultValue(ApprovalStatus.Pending)
            .IsRequired();
        builder.Property(x => x.RejectionReason).HasColumnType("nvarchar(500)");
        builder.Property(x => x.IsActive).HasDefaultValue(true).IsRequired();
        builder.Property(x => x.CreatedAtUtc).HasColumnType("datetime2(7)").IsRequired();
        builder.Property(x => x.UpdatedAtUtc).HasColumnType("datetime2(7)").IsRequired();

        builder.HasIndex(x => new { x.ApprovalStatus, x.IsActive, x.CityArea })
            .HasDatabaseName("IX_Restaurants_Filter");

        builder.HasOne<AppUser>()
            .WithMany()
            .HasForeignKey(x => x.OwnerUserId)
            .OnDelete(DeleteBehavior.NoAction);

        builder.HasOne<StoredFile>()
            .WithMany()
            .HasForeignKey(x => x.ImageFileId)
            .OnDelete(DeleteBehavior.NoAction);

        builder.HasOne<AppUser>()
            .WithMany()
            .HasForeignKey(x => x.ApprovedByAdminId)
            .OnDelete(DeleteBehavior.NoAction);
    }
}
