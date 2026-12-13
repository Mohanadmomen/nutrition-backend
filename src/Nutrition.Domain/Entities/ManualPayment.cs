using Nutrition.Domain.Enums;

namespace Nutrition.Domain.Entities;

public class ManualPayment
{
    public Guid Id { get; set; }
    public Guid BookingId { get; set; }
    public PaymentMethod Method { get; set; }
    public string ReferenceNumber { get; set; } = string.Empty;
    public Guid ScreenshotFileId { get; set; }
    public decimal SubmittedAmount { get; set; }
    public DateTime SubmittedAtUtc { get; set; }
    public PaymentReviewStatus ReviewStatus { get; set; } = PaymentReviewStatus.Pending;
    public Guid? ReviewedByAdminId { get; set; }
    public DateTime? ReviewedAtUtc { get; set; }
    public string? RejectionReason { get; set; }
}
