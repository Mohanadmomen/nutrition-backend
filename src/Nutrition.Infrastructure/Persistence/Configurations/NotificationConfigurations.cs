using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Nutrition.Domain.Entities;
using Nutrition.Infrastructure.Identity;

namespace Nutrition.Infrastructure.Persistence.Configurations;

public sealed class DevicePushTokenConfiguration : IEntityTypeConfiguration<DevicePushToken>
{
    public void Configure(EntityTypeBuilder<DevicePushToken> builder)
    {
        builder.ToTable("DevicePushTokens", t =>
        {
            t.HasCheckConstraint("CK_DevicePushTokens_Platform", "[Platform] IN (1, 2)");
        });

        builder.HasKey(x => x.Id);
        builder.Property(x => x.FcmToken).HasColumnType("nvarchar(512)").IsRequired();
        builder.Property(x => x.Platform).HasColumnType("tinyint").IsRequired();
        builder.Property(x => x.IsActive).HasDefaultValue(true).IsRequired();
        builder.Property(x => x.UpdatedAtUtc).HasColumnType("datetime2(7)").IsRequired();

        builder.HasIndex(x => x.FcmToken)
            .IsUnique()
            .HasDatabaseName("UX_DevicePushTokens_Token");

        builder.HasOne<AppUser>()
            .WithMany()
            .HasForeignKey(x => x.UserId)
            .OnDelete(DeleteBehavior.NoAction);
    }
}

public sealed class NotificationLogConfiguration : IEntityTypeConfiguration<NotificationLog>
{
    public void Configure(EntityTypeBuilder<NotificationLog> builder)
    {
        builder.ToTable("NotificationLogs");

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Type).HasColumnType("nvarchar(50)").IsRequired();
        builder.Property(x => x.TitleEn).HasColumnType("nvarchar(150)").IsRequired();
        builder.Property(x => x.TitleAr).HasColumnType("nvarchar(150)").IsRequired();
        builder.Property(x => x.BodyEn).HasColumnType("nvarchar(500)").IsRequired();
        builder.Property(x => x.BodyAr).HasColumnType("nvarchar(500)").IsRequired();
        builder.Property(x => x.IsRead).HasDefaultValue(false).IsRequired();
        builder.Property(x => x.CreatedAtUtc).HasColumnType("datetime2(7)").IsRequired();

        builder.HasIndex(x => new { x.UserId, x.IsRead, x.CreatedAtUtc })
            .IsDescending(false, false, true)
            .HasDatabaseName("IX_NotificationLogs_User");

        builder.HasOne<AppUser>()
            .WithMany()
            .HasForeignKey(x => x.UserId)
            .OnDelete(DeleteBehavior.NoAction);
    }
}
