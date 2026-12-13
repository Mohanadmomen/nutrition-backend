using Nutrition.Domain.Enums;

namespace Nutrition.Domain.Entities;

public class DoctorProfile
{
    public Guid UserId { get; set; }
    public string Specialty { get; set; } = string.Empty;
    public string? Bio { get; set; }
    public decimal SessionPriceEgp { get; set; }
    public int SessionDurationMinutes { get; set; } = 45;
    public string LicenseNumber { get; set; } = string.Empty;
    public Guid LicenseFileId { get; set; }
    public Guid? AvatarFileId { get; set; }
    public ApprovalStatus ApprovalStatus { get; set; } = ApprovalStatus.Pending;
    public string? RejectionReason { get; set; }
    public Guid? ApprovedByAdminId { get; set; }
    public DateTime? ApprovedAtUtc { get; set; }
    public decimal AverageRating { get; set; }
    public int ReviewCount { get; set; }
    public DateTime UpdatedAtUtc { get; set; }
}
