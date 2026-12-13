using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Nutrition.Domain.Entities;
using Nutrition.Domain.Enums;
using Nutrition.Infrastructure.Identity;

namespace Nutrition.Infrastructure.Persistence.Configurations;

public sealed class RestaurantOfferConfiguration : IEntityTypeConfiguration<RestaurantOffer>
{
    public void Configure(EntityTypeBuilder<RestaurantOffer> builder)
    {
        builder.ToTable("RestaurantOffers", t =>
        {
            t.HasCheckConstraint("CK_RestaurantOffers_DateRange", "[EndsAtUtc] > [StartsAtUtc]");
            t.HasCheckConstraint("CK_RestaurantOffers_ApprovalStatus", "[ApprovalStatus] IN (0, 1, 2)");
        });

        builder.HasKey(x => x.Id);

        builder.Property(x => x.TitleEn).HasColumnType("nvarchar(150)").IsRequired();
        builder.Property(x => x.TitleAr).HasColumnType("nvarchar(150)").IsRequired();
        builder.Property(x => x.DescriptionEn).HasColumnType("nvarchar(1000)");
        builder.Property(x => x.DescriptionAr).HasColumnType("nvarchar(1000)");
        builder.Property(x => x.DiscountLabel).HasColumnType("nvarchar(50)");
        builder.Property(x => x.StartsAtUtc).HasColumnType("datetime2(7)").IsRequired();
        builder.Property(x => x.EndsAtUtc).HasColumnType("datetime2(7)").IsRequired();
        builder.Property(x => x.ApprovalStatus)
            .HasColumnType("tinyint")
            .HasDefaultValue(ApprovalStatus.Pending)
            .IsRequired();
        builder.Property(x => x.RejectionReason).HasColumnType("nvarchar(500)");
        builder.Property(x => x.IsActive).HasDefaultValue(true).IsRequired();
        builder.Property(x => x.CreatedAtUtc).HasColumnType("datetime2(7)").IsRequired();
        builder.Property(x => x.UpdatedAtUtc).HasColumnType("datetime2(7)").IsRequired();

        builder.HasIndex(x => new { x.ApprovalStatus, x.IsActive, x.StartsAtUtc, x.EndsAtUtc, x.RestaurantId })
            .HasDatabaseName("IX_RestaurantOffers_Active");

        builder.HasOne<Restaurant>()
            .WithMany()
            .HasForeignKey(x => x.RestaurantId)
            .OnDelete(DeleteBehavior.NoAction);

        builder.HasOne<AppUser>()
            .WithMany()
            .HasForeignKey(x => x.ApprovedByAdminId)
            .OnDelete(DeleteBehavior.NoAction);
    }
}
