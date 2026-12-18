namespace Nutrition.Domain.Entities;

public class PatientHealthProfile
{
    public Guid PatientId { get; set; }
    public decimal? HeightCm { get; set; }
    public decimal? StartingWeightKg { get; set; }
    public decimal? TargetWeightKg { get; set; }
    public int DailyCalorieTarget { get; set; } = 1950;
    public int ProteinTargetG { get; set; } = 140;
    public int CarbsTargetG { get; set; } = 200;
    public int FatTargetG { get; set; } = 60;
    public string? GoalSummary { get; set; }
    public string? Allergies { get; set; }
    public string? MedicalNotes { get; set; }
    public DateTime UpdatedAtUtc { get; set; }
}
