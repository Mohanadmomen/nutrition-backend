using System.Text.Json;
using Nutrition.Application.Common.Interfaces;
using Nutrition.Domain.Entities;

namespace Nutrition.Infrastructure.Auditing;

public sealed class AdminAuditLogger : IAuditLogger
{
    private readonly IAppDbContext _db;
    private readonly IClock _clock;

    public AdminAuditLogger(IAppDbContext db, IClock clock)
    {
        _db = db;
        _clock = clock;
    }

    public void Stage(
        Guid adminUserId,
        string action,
        string targetEntityType,
        string targetEntityId,
        object? details = null,
        string? ipAddress = null)
    {
        _db.AdminAuditLogs.Add(new AdminAuditLog
        {
            Id = Guid.NewGuid(),
            AdminUserId = adminUserId,
            Action = action,
            TargetEntityType = targetEntityType,
            TargetEntityId = targetEntityId,
            DetailsJson = details is null ? null : JsonSerializer.Serialize(details),
            IpAddress = ipAddress,
            CreatedAtUtc = _clock.UtcNow
        });
    }
}
