using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Nutrition.Domain.Entities;
using Nutrition.Infrastructure.Identity;

namespace Nutrition.Infrastructure.Persistence.Configurations;

public sealed class StoredFileConfiguration : IEntityTypeConfiguration<StoredFile>
{
    public void Configure(EntityTypeBuilder<StoredFile> builder)
    {
        builder.ToTable("StoredFiles", t =>
        {
            t.HasCheckConstraint("CK_StoredFiles_Category", "[Category] BETWEEN 1 AND 4");
            t.HasCheckConstraint("CK_StoredFiles_SizeBytes", "[SizeBytes] > 0");
        });

        builder.HasKey(x => x.Id);

        builder.Property(x => x.Category)
            .HasColumnType("tinyint")
            .IsRequired();

        builder.Property(x => x.OriginalFileName)
            .HasColumnType("nvarchar(255)")
            .IsRequired();

        builder.Property(x => x.RelativePath)
            .HasColumnType("nvarchar(500)")
            .IsRequired();

        builder.Property(x => x.ContentType)
            .HasColumnType("nvarchar(100)")
            .IsRequired();

        builder.Property(x => x.SizeBytes)
            .IsRequired();

        builder.Property(x => x.Sha256Hash)
            .HasColumnType("nvarchar(64)")
            .IsRequired();

        builder.Property(x => x.IsDeleted)
            .HasDefaultValue(false)
            .IsRequired();

        builder.Property(x => x.CreatedAtUtc)
            .HasColumnType("datetime2(7)")
            .IsRequired();

        builder.HasIndex(x => x.RelativePath)
            .IsUnique()
            .HasDatabaseName("UX_StoredFiles_RelativePath");

        builder.HasOne<AppUser>()
            .WithMany()
            .HasForeignKey(x => x.OwnerUserId)
            .OnDelete(DeleteBehavior.NoAction);
    }
}
