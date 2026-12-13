using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Nutrition.Domain.Entities;

namespace Nutrition.Infrastructure.Persistence.Configurations;

public sealed class DoctorAvailabilitySlotConfiguration : IEntityTypeConfiguration<DoctorAvailabilitySlot>
{
    public void Configure(EntityTypeBuilder<DoctorAvailabilitySlot> builder)
    {
        builder.ToTable("DoctorAvailabilitySlots", t =>
        {
            t.HasCheckConstraint("CK_DoctorAvailabilitySlots_EndAfterStart", "[EndAtUtc] > [StartAtUtc]");
        });

        builder.HasKey(x => x.Id);

        builder.Property(x => x.StartAtUtc)
            .HasColumnType("datetime2(7)")
            .IsRequired();

        builder.Property(x => x.EndAtUtc)
            .HasColumnType("datetime2(7)")
            .IsRequired();

        builder.Property(x => x.IsCancelledByDoctor)
            .HasDefaultValue(false)
            .IsRequired();

        builder.Property(x => x.RowVersion)
            .IsRowVersion()
            .IsConcurrencyToken();

        builder.Property(x => x.CreatedAtUtc)
            .HasColumnType("datetime2(7)")
            .IsRequired();

        builder.HasIndex(x => new { x.DoctorId, x.StartAtUtc })
            .IsUnique()
            .HasFilter("[IsCancelledByDoctor] = 0")
            .HasDatabaseName("UX_Slots_Doctor_Start");

        builder.HasOne<DoctorProfile>()
            .WithMany()
            .HasForeignKey(x => x.DoctorId)
            .OnDelete(DeleteBehavior.NoAction);
    }
}
