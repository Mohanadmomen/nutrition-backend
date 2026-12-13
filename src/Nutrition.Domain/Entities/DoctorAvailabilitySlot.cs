namespace Nutrition.Domain.Entities;

public class DoctorAvailabilitySlot
{
    public Guid Id { get; set; }
    public Guid DoctorId { get; set; }
    public DateTime StartAtUtc { get; set; }
    public DateTime EndAtUtc { get; set; }
    public bool IsCancelledByDoctor { get; set; }
    public byte[] RowVersion { get; set; } = [];
    public DateTime CreatedAtUtc { get; set; }

    public bool Overlaps(DateTime otherStartUtc, DateTime otherEndUtc) =>
        StartAtUtc < otherEndUtc && otherStartUtc < EndAtUtc;
}
