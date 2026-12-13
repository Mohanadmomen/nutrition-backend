namespace Nutrition.Domain.Entities;

public class WaterGoal
{
    public Guid PatientId { get; set; }
    public int DailyTargetMl { get; set; } = 2500;
    public bool ReminderEnabled { get; set; } = true;
    public int ReminderIntervalMinutes { get; set; } = 120;
    public TimeOnly QuietHoursStartLocal { get; set; } = new(22, 0);
    public TimeOnly QuietHoursEndLocal { get; set; } = new(8, 0);
    public DateTime UpdatedAtUtc { get; set; }
}
