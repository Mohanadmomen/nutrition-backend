using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Nutrition.Domain.Entities;
using Nutrition.Infrastructure.Identity;

namespace Nutrition.Infrastructure.Persistence.Configurations;

public sealed class DoctorReviewConfiguration : IEntityTypeConfiguration<DoctorReview>
{
    public void Configure(EntityTypeBuilder<DoctorReview> builder)
    {
        builder.ToTable("DoctorReviews", t =>
        {
            t.HasCheckConstraint("CK_DoctorReviews_Rating", "[Rating] BETWEEN 1 AND 5");
        });

        builder.HasKey(x => x.Id);

        builder.Property(x => x.Rating).HasColumnType("tinyint").IsRequired();
        builder.Property(x => x.Comment).HasColumnType("nvarchar(1000)");
        builder.Property(x => x.CreatedAtUtc).HasColumnType("datetime2(7)").IsRequired();

        builder.HasIndex(x => x.BookingId)
            .IsUnique()
            .HasDatabaseName("UX_DoctorReviews_BookingId");

        builder.HasIndex(x => new { x.DoctorId, x.CreatedAtUtc })
            .IsDescending(false, true)
            .HasDatabaseName("IX_DoctorReviews_Doctor");

        builder.HasOne<Booking>()
            .WithOne()
            .HasForeignKey<DoctorReview>(x => x.BookingId)
            .OnDelete(DeleteBehavior.NoAction);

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
