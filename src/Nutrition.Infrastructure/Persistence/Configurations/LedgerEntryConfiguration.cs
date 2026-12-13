using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Nutrition.Domain.Entities;
using Nutrition.Infrastructure.Identity;

namespace Nutrition.Infrastructure.Persistence.Configurations;

public sealed class LedgerEntryConfiguration : IEntityTypeConfiguration<LedgerEntry>
{
    public void Configure(EntityTypeBuilder<LedgerEntry> builder)
    {
        builder.ToTable("LedgerEntries", t =>
        {
            t.HasCheckConstraint("CK_LedgerEntries_EntryType", "[EntryType] BETWEEN 1 AND 6");
            t.HasCheckConstraint("CK_LedgerEntries_Amount", "[Amount] > 0");
        });

        builder.HasKey(x => x.Id);

        builder.Property(x => x.EntryType).HasColumnType("tinyint").IsRequired();
        builder.Property(x => x.Amount).HasColumnType("decimal(18,2)").IsRequired();
        builder.Property(x => x.IsVoided).HasDefaultValue(false).IsRequired();
        builder.Property(x => x.VoidReason).HasColumnType("nvarchar(250)");
        builder.Property(x => x.ExternalTransferReference).HasColumnType("nvarchar(100)");
        builder.Property(x => x.Notes).HasColumnType("nvarchar(500)");
        builder.Property(x => x.CreatedAtUtc).HasColumnType("datetime2(7)").IsRequired();

        // Idempotency guard: each financial event type can occur at most once per booking.
        builder.HasIndex(x => new { x.BookingId, x.EntryType })
            .IsUnique()
            .HasDatabaseName("UX_LedgerEntries_Booking_Type");

        builder.HasIndex(x => new { x.DoctorId, x.EntryType, x.IsVoided, x.CreatedAtUtc })
            .IsDescending(false, false, false, true)
            .HasDatabaseName("IX_LedgerEntries_Doctor");

        builder.HasIndex(x => new { x.PatientId, x.EntryType, x.CreatedAtUtc })
            .IsDescending(false, false, true)
            .HasDatabaseName("IX_LedgerEntries_Patient");

        builder.HasOne<Booking>()
            .WithMany()
            .HasForeignKey(x => x.BookingId)
            .OnDelete(DeleteBehavior.NoAction);

        builder.HasOne<DoctorProfile>()
            .WithMany()
            .HasForeignKey(x => x.DoctorId)
            .OnDelete(DeleteBehavior.NoAction);

        builder.HasOne<AppUser>()
            .WithMany()
            .HasForeignKey(x => x.PatientId)
            .OnDelete(DeleteBehavior.NoAction);

        builder.HasOne<AppUser>()
            .WithMany()
            .HasForeignKey(x => x.TriggeredByUserId)
            .OnDelete(DeleteBehavior.NoAction);

        builder.HasOne<AppUser>()
            .WithMany()
            .HasForeignKey(x => x.RecordedByAdminId)
            .OnDelete(DeleteBehavior.NoAction);
    }
}
