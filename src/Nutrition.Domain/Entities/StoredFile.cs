using Nutrition.Domain.Enums;

namespace Nutrition.Domain.Entities;

public class StoredFile
{
    public Guid Id { get; set; }
    public Guid OwnerUserId { get; set; }
    public FileCategory Category { get; set; }
    public string OriginalFileName { get; set; } = string.Empty;
    public string RelativePath { get; set; } = string.Empty;
    public string ContentType { get; set; } = string.Empty;
    public long SizeBytes { get; set; }
    public string Sha256Hash { get; set; } = string.Empty;
    public bool IsDeleted { get; set; }
    public DateTime CreatedAtUtc { get; set; }
}
