using Nutrition.Domain.Enums;

namespace Nutrition.Domain.Entities;

public class LedgerEntry
{
    public Guid Id { get; set; }
    public Guid BookingId { get; set; }
    public Guid? DoctorId { get; set; }
    public Guid? PatientId { get; set; }
    public LedgerEntryType EntryType { get; set; }
    public decimal Amount { get; set; }
    public bool IsVoided { get; set; }
    public string? VoidReason { get; set; }
    public string? ExternalTransferReference { get; set; }
    public string? Notes { get; set; }
    public Guid TriggeredByUserId { get; set; }
    public Guid? RecordedByAdminId { get; set; }
    public DateTime CreatedAtUtc { get; set; }
}
