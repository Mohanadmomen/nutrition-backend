namespace Nutrition.Application.Common.Interfaces;

public interface ICurrentUserService
{
    Guid? UserId { get; }
    string? Role { get; }
    string? ClientIp { get; }
    string PreferredCulture { get; }
    bool IsAuthenticated { get; }
}
