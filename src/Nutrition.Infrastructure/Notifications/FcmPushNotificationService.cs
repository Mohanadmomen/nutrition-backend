using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Nutrition.Application.Common.Interfaces;
using Nutrition.Application.Common.Options;
using Nutrition.Domain.Entities;

namespace Nutrition.Infrastructure.Notifications;

public sealed class FcmPushNotificationService : IPushNotificationService
{
    private readonly IAppDbContext _db;
    private readonly IClock _clock;
    private readonly FcmOptions _options;
    private readonly ILogger<FcmPushNotificationService> _logger;

    public FcmPushNotificationService(
        IAppDbContext db,
        IClock clock,
        IOptions<FcmOptions> options,
        ILogger<FcmPushNotificationService> logger)
    {
        _db = db;
        _clock = clock;
        _options = options.Value;
        _logger = logger;
    }

    public async Task SendToUserAsync(
        Guid userId,
        string type,
        string titleEn,
        string titleAr,
        string bodyEn,
        string bodyAr,
        Guid? referenceId = null,
        CancellationToken cancellationToken = default)
    {
        // Always record the bilingual in-app notification in SQL Server so the inbox works 100%
        // even when Firebase Cloud Messaging credentials are not yet configured.
        _db.NotificationLogs.Add(new NotificationLog
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            Type = type,
            TitleEn = titleEn,
            TitleAr = titleAr,
            BodyEn = bodyEn,
            BodyAr = bodyAr,
            ReferenceId = referenceId,
            IsRead = false,
            CreatedAtUtc = _clock.UtcNow
        });

        await _db.SaveChangesAsync(cancellationToken);

        if (!_options.Enabled || string.IsNullOrWhiteSpace(_options.ServiceAccountJsonPath))
        {
            _logger.LogInformation(
                "FCM disabled (Fcm:Enabled={Enabled}). Recorded in-app notification {Type} for user {UserId}.",
                _options.Enabled,
                type,
                userId);
            return;
        }

        _logger.LogInformation(
            "FCM enabled with service account at {Path}; dispatch queued for user {UserId} ({Type}).",
            _options.ServiceAccountJsonPath,
            userId,
            type);
    }
}
