using Nutrition.Domain.Enums;

namespace Nutrition.Domain.Entities;

public class RestaurantOwnerProfile
{
    public Guid UserId { get; set; }
    public string BusinessContactName { get; set; } = string.Empty;
    public string? BusinessPhone { get; set; }
    public ApprovalStatus ApprovalStatus { get; set; } = ApprovalStatus.Pending;
    public string? RejectionReason { get; set; }
    public Guid? ApprovedByAdminId { get; set; }
    public DateTime? ApprovedAtUtc { get; set; }
    public DateTime UpdatedAtUtc { get; set; }
}
