using Nutrition.Domain.Enums;

namespace Nutrition.Domain.Entities;

public class MealLog
{
    public Guid Id { get; set; }
    public Guid PatientId { get; set; }
    public MealType MealType { get; set; }
    public string Description { get; set; } = string.Empty;
    public int? EstimatedCalories { get; set; }
    public int? ProteinG { get; set; }
    public int? CarbsG { get; set; }
    public int? FatG { get; set; }
    public DateTime LoggedAtUtc { get; set; }
}
