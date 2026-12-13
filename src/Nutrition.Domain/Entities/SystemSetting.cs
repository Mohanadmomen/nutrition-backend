namespace Nutrition.Domain.Entities;

public class SystemSetting
{
    public string Key { get; set; } = string.Empty;
    public string Value { get; set; } = string.Empty;
    public Guid? UpdatedByAdminId { get; set; }
    public DateTime UpdatedAtUtc { get; set; }
}
