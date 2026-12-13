using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Nutrition.Domain.Entities;
using Nutrition.Infrastructure.Identity;

namespace Nutrition.Infrastructure.Persistence.Configurations;

public sealed class AdminAuditLogConfiguration : IEntityTypeConfiguration<AdminAuditLog>
{
    public void Configure(EntityTypeBuilder<AdminAuditLog> builder)
    {
        builder.ToTable("AdminAuditLogs");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.Action).HasColumnType("nvarchar(80)").IsRequired();
        builder.Property(x => x.TargetEntityType).HasColumnType("nvarchar(80)").IsRequired();
        builder.Property(x => x.TargetEntityId).HasColumnType("nvarchar(80)").IsRequired();
        builder.Property(x => x.DetailsJson).HasColumnType("nvarchar(max)");
        builder.Property(x => x.IpAddress).HasColumnType("nvarchar(45)");
        builder.Property(x => x.CreatedAtUtc).HasColumnType("datetime2(7)").IsRequired();

        builder.HasIndex(x => x.CreatedAtUtc)
            .IsDescending()
            .HasDatabaseName("IX_AdminAuditLogs_Created");

        builder.HasIndex(x => new { x.TargetEntityType, x.TargetEntityId })
            .HasDatabaseName("IX_AdminAuditLogs_Target");

        builder.HasOne<AppUser>()
            .WithMany()
            .HasForeignKey(x => x.AdminUserId)
            .OnDelete(DeleteBehavior.NoAction);
    }
}
