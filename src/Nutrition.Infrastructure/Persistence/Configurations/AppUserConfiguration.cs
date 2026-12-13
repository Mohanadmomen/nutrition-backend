using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Nutrition.Infrastructure.Identity;

namespace Nutrition.Infrastructure.Persistence.Configurations;

public sealed class AppUserConfiguration : IEntityTypeConfiguration<AppUser>
{
    public void Configure(EntityTypeBuilder<AppUser> builder)
    {
        builder.ToTable(t =>
        {
            t.HasCheckConstraint("CK_AspNetUsers_PreferredLocale", "[PreferredLocale] IN (N'ar', N'en')");
        });

        builder.Property(u => u.FullName)
            .HasColumnType("nvarchar(150)")
            .IsRequired();

        builder.Property(u => u.PreferredLocale)
            .HasColumnType("nvarchar(10)")
            .HasDefaultValue("ar")
            .IsRequired();

        builder.Property(u => u.CityArea)
            .HasColumnType("nvarchar(100)");

        builder.Property(u => u.IsActive)
            .HasDefaultValue(true)
            .IsRequired();

        builder.Property(u => u.IsDeleted)
            .HasDefaultValue(false)
            .IsRequired();

        builder.Property(u => u.DeletedAtUtc)
            .HasColumnType("datetime2(7)");

        builder.Property(u => u.CreatedAtUtc)
            .HasColumnType("datetime2(7)")
            .IsRequired();
    }
}
