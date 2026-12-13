using Nutrition.Domain.Enums;

namespace Nutrition.Domain.Entities;

public class Booking
{
    public Guid Id { get; set; }
    public string BookingReference { get; set; } = string.Empty;
    public Guid PatientId { get; set; }
    public Guid DoctorId { get; set; }
    public Guid DoctorAvailabilitySlotId { get; set; }
    public BookingStatus Status { get; set; } = BookingStatus.Held;
    public DateTime SessionStartAtUtc { get; set; }
    public DateTime SessionEndAtUtc { get; set; }
    public DateTime? HoldExpiresAtUtc { get; set; }

    public decimal SessionPriceSnapshot { get; set; }
    public decimal CommissionRateSnapshot { get; set; }
    public decimal GrossAmount { get; set; }
    public decimal CommissionAmount { get; set; }
    public decimal DoctorNetAmount { get; set; }

    public string? GoogleMeetUrl { get; set; }
    public string? CancelledByRole { get; set; }
    public string? CancellationReason { get; set; }
    public DateTime? CancelledAtUtc { get; set; }
    public RefundEligibility RefundEligibility { get; set; } = RefundEligibility.None;

    public byte[] RowVersion { get; set; } = [];
    public DateTime CreatedAtUtc { get; set; }
    public DateTime UpdatedAtUtc { get; set; }

    public bool IsMeetUrlVisibleToPatient =>
        Status is BookingStatus.Confirmed or BookingStatus.Completed;
}
