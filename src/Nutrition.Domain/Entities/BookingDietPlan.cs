namespace Nutrition.Domain.Entities;

public class BookingDietPlan
{
    public Guid Id { get; set; }
    public Guid BookingId { get; set; }
    public Guid DoctorId { get; set; }
    public Guid PatientId { get; set; }
    public string Title { get; set; } = string.Empty;
    public int DailyCalorieTarget { get; set; }
    public int ProteinTargetG { get; set; }
    public int WaterTargetMl { get; set; } = 2500;
    public string? Notes { get; set; }
    public Guid? PdfFileId { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public DateTime UpdatedAtUtc { get; set; }
}
