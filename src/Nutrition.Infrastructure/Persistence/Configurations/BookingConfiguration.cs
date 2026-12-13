using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Nutrition.Domain.Entities;
using Nutrition.Domain.Enums;
using Nutrition.Infrastructure.Identity;

namespace Nutrition.Infrastructure.Persistence.Configurations;

public sealed class BookingConfiguration : IEntityTypeConfiguration<Booking>
{
    public void Configure(EntityTypeBuilder<Booking> builder)
    {
        builder.ToTable("Bookings", t =>
        {
            t.HasCheckConstraint("CK_Bookings_Status", "[Status] BETWEEN 0 AND 6");
            t.HasCheckConstraint("CK_Bookings_SessionRange", "[SessionEndAtUtc] > [SessionStartAtUtc]");
            t.HasCheckConstraint("CK_Bookings_SessionPrice", "[SessionPriceSnapshot] > 0");
            t.HasCheckConstraint("CK_Bookings_CommissionRate", "[CommissionRateSnapshot] BETWEEN 0 AND 1");
            t.HasCheckConstraint("CK_Bookings_GrossAmount", "[GrossAmount] > 0");
            t.HasCheckConstraint("CK_Bookings_CommissionAmount", "[CommissionAmount] >= 0");
            t.HasCheckConstraint("CK_Bookings_DoctorNetAmount", "[DoctorNetAmount] >= 0");
            t.HasCheckConstraint("CK_Bookings_MoneySplit", "[GrossAmount] = [CommissionAmount] + [DoctorNetAmount]");
            t.HasCheckConstraint("CK_Bookings_RefundEligibility", "[RefundEligibility] IN (0, 1)");
        });

        builder.HasKey(x => x.Id);

        builder.Property(x => x.BookingReference)
            .HasColumnType("nvarchar(30)")
            .IsRequired();

        builder.Property(x => x.Status)
            .HasColumnType("tinyint")
            .HasDefaultValue(BookingStatus.Held)
            .IsRequired();

        builder.Property(x => x.SessionStartAtUtc).HasColumnType("datetime2(7)").IsRequired();
        builder.Property(x => x.SessionEndAtUtc).HasColumnType("datetime2(7)").IsRequired();
        builder.Property(x => x.HoldExpiresAtUtc).HasColumnType("datetime2(7)");

        builder.Property(x => x.SessionPriceSnapshot).HasColumnType("decimal(18,2)").IsRequired();
        builder.Property(x => x.CommissionRateSnapshot).HasColumnType("decimal(5,4)").IsRequired();
        builder.Property(x => x.GrossAmount).HasColumnType("decimal(18,2)").IsRequired();
        builder.Property(x => x.CommissionAmount).HasColumnType("decimal(18,2)").IsRequired();
        builder.Property(x => x.DoctorNetAmount).HasColumnType("decimal(18,2)").IsRequired();

        builder.Property(x => x.GoogleMeetUrl).HasColumnType("nvarchar(500)");
        builder.Property(x => x.CancelledByRole).HasColumnType("nvarchar(20)");
        builder.Property(x => x.CancellationReason).HasColumnType("nvarchar(500)");
        builder.Property(x => x.CancelledAtUtc).HasColumnType("datetime2(7)");

        builder.Property(x => x.RefundEligibility)
            .HasColumnType("tinyint")
            .HasDefaultValue(RefundEligibility.None)
            .IsRequired();

        builder.Property(x => x.RowVersion)
            .IsRowVersion()
            .IsConcurrencyToken();

        builder.Property(x => x.CreatedAtUtc).HasColumnType("datetime2(7)").IsRequired();
        builder.Property(x => x.UpdatedAtUtc).HasColumnType("datetime2(7)").IsRequired();

        // Critical filtered unique index making double-booking impossible at the SQL Server storage layer.
        builder.HasIndex(x => x.DoctorAvailabilitySlotId)
            .IsUnique()
            .HasFilter("[Status] IN (0, 1, 2, 3)")
            .HasDatabaseName("UX_Bookings_ActiveSlot");

        builder.HasIndex(x => x.BookingReference)
            .IsUnique()
            .HasDatabaseName("UX_Bookings_Reference");

        builder.HasIndex(x => new { x.Status, x.HoldExpiresAtUtc })
            .HasFilter("[Status] = 0")
            .HasDatabaseName("IX_Bookings_HoldExpiry");

        builder.HasIndex(x => new { x.PatientId, x.CreatedAtUtc })
            .IsDescending(false, true)
            .HasDatabaseName("IX_Bookings_Patient");

        builder.HasIndex(x => new { x.DoctorId, x.SessionStartAtUtc })
            .IsDescending(false, true)
            .HasDatabaseName("IX_Bookings_Doctor");

        builder.HasOne<AppUser>()
            .WithMany()
            .HasForeignKey(x => x.PatientId)
            .OnDelete(DeleteBehavior.NoAction);

        builder.HasOne<DoctorProfile>()
            .WithMany()
            .HasForeignKey(x => x.DoctorId)
            .OnDelete(DeleteBehavior.NoAction);

        builder.HasOne<DoctorAvailabilitySlot>()
            .WithMany()
            .HasForeignKey(x => x.DoctorAvailabilitySlotId)
            .OnDelete(DeleteBehavior.NoAction);
    }
}
