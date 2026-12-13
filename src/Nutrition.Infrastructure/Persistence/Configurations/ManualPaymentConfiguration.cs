using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Nutrition.Domain.Entities;
using Nutrition.Domain.Enums;
using Nutrition.Infrastructure.Identity;

namespace Nutrition.Infrastructure.Persistence.Configurations;

public sealed class ManualPaymentConfiguration : IEntityTypeConfiguration<ManualPayment>
{
    public void Configure(EntityTypeBuilder<ManualPayment> builder)
    {
        builder.ToTable("ManualPayments", t =>
        {
            t.HasCheckConstraint("CK_ManualPayments_Method", "[Method] IN (1, 2)");
            t.HasCheckConstraint("CK_ManualPayments_SubmittedAmount", "[SubmittedAmount] > 0");
            t.HasCheckConstraint("CK_ManualPayments_ReviewStatus", "[ReviewStatus] IN (0, 1, 2)");
        });

        builder.HasKey(x => x.Id);

        builder.Property(x => x.Method).HasColumnType("tinyint").IsRequired();
        builder.Property(x => x.ReferenceNumber).HasColumnType("nvarchar(100)").IsRequired();
        builder.Property(x => x.SubmittedAmount).HasColumnType("decimal(18,2)").IsRequired();
        builder.Property(x => x.SubmittedAtUtc).HasColumnType("datetime2(7)").IsRequired();

        builder.Property(x => x.ReviewStatus)
            .HasColumnType("tinyint")
            .HasDefaultValue(PaymentReviewStatus.Pending)
            .IsRequired();

        builder.Property(x => x.ReviewedAtUtc).HasColumnType("datetime2(7)");
        builder.Property(x => x.RejectionReason).HasColumnType("nvarchar(500)");

        builder.HasIndex(x => x.BookingId)
            .IsUnique()
            .HasDatabaseName("UX_ManualPayments_BookingId");

        // Blocks reusing a reference number while Pending (0) or Approved (1).
        // Rejected (2) payments release the reference so genuine patients can resubmit.
        builder.HasIndex(x => x.ReferenceNumber)
            .IsUnique()
            .HasFilter("[ReferenceNumber] IS NOT NULL AND [ReviewStatus] IN (0, 1)")
            .HasDatabaseName("UX_ManualPayments_ReferenceNumber");

        builder.HasOne<Booking>()
            .WithOne()
            .HasForeignKey<ManualPayment>(x => x.BookingId)
            .OnDelete(DeleteBehavior.NoAction);

        builder.HasOne<StoredFile>()
            .WithMany()
            .HasForeignKey(x => x.ScreenshotFileId)
            .OnDelete(DeleteBehavior.NoAction);

        builder.HasOne<AppUser>()
            .WithMany()
            .HasForeignKey(x => x.ReviewedByAdminId)
            .OnDelete(DeleteBehavior.NoAction);
    }
}
