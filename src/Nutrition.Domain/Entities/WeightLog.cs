namespace Nutrition.Domain.Entities;

public class WeightLog
{
    public Guid Id { get; set; }
    public Guid PatientId { get; set; }
    public decimal WeightKg { get; set; }
    public DateTime LoggedAtUtc { get; set; }
    public string? Note { get; set; }
}
