using Nutrition.Domain.Enums;

namespace Nutrition.Domain.Entities;

public class DevicePushToken
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }
    public string FcmToken { get; set; } = string.Empty;
    public DevicePlatform Platform { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime UpdatedAtUtc { get; set; }
}
