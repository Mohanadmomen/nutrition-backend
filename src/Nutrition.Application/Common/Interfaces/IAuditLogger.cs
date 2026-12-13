namespace Nutrition.Application.Common.Interfaces;

public interface IAuditLogger
{
    void Stage(
        Guid adminUserId,
        string action,
        string targetEntityType,
        string targetEntityId,
        object? details = null,
        string? ipAddress = null);
}
