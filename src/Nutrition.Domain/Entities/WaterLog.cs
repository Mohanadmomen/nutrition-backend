namespace Nutrition.Domain.Entities;

public class WaterLog
{
    public Guid Id { get; set; }
    public Guid PatientId { get; set; }
    public int AmountMl { get; set; }
    public DateTime LoggedAtUtc { get; set; }
}
