using Microsoft.EntityFrameworkCore;
using Nutrition.Application.Common.Interfaces;
using Nutrition.Domain.Entities;
using Nutrition.Domain.Enums;
using Nutrition.Domain.Exceptions;

namespace Nutrition.Application.Notifications;

public sealed record RegisterPushTokenRequest(string FcmToken, string Platform);

public sealed record NotificationDto(
    Guid Id,
    string Type,
    string TitleEn,
    string TitleAr,
    string BodyEn,
    string BodyAr,
    Guid? ReferenceId,
    bool IsRead,
    DateTime CreatedAtUtc);

public interface INotificationService
{
    Task RegisterTokenAsync(Guid userId, RegisterPushTokenRequest request, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<NotificationDto>> GetInboxAsync(Guid userId, int take = 50, CancellationToken cancellationToken = default);
    Task MarkReadAsync(Guid userId, Guid notificationId, CancellationToken cancellationToken = default);
}

public sealed class NotificationService : INotificationService
{
    private readonly IAppDbContext _db;
    private readonly IClock _clock;

    public NotificationService(IAppDbContext db, IClock clock)
    {
        _db = db;
        _clock = clock;
    }

    public async Task RegisterTokenAsync(Guid userId, RegisterPushTokenRequest request, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(request.FcmToken))
        {
            throw DomainException.BadRequest("token-required", "FCM token is required.");
        }

        var platform = request.Platform.Equals("iOS", StringComparison.OrdinalIgnoreCase)
            ? DevicePlatform.iOS
            : DevicePlatform.Android;

        var trimmed = request.FcmToken.Trim();
        var existing = await _db.DevicePushTokens.FirstOrDefaultAsync(t => t.FcmToken == trimmed, cancellationToken);
        var now = _clock.UtcNow;

        if (existing is null)
        {
            _db.DevicePushTokens.Add(new DevicePushToken
            {
                Id = Guid.NewGuid(),
                UserId = userId,
                FcmToken = trimmed,
                Platform = platform,
                IsActive = true,
                UpdatedAtUtc = now
            });
        }
        else
        {
            existing.UserId = userId;
            existing.Platform = platform;
            existing.IsActive = true;
            existing.UpdatedAtUtc = now;
        }

        await _db.SaveChangesAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<NotificationDto>> GetInboxAsync(Guid userId, int take = 50, CancellationToken cancellationToken = default)
    {
        return await _db.NotificationLogs.AsNoTracking()
            .Where(n => n.UserId == userId)
            .OrderByDescending(n => n.CreatedAtUtc)
            .Take(Math.Clamp(take, 1, 100))
            .Select(n => new NotificationDto(
                n.Id, n.Type, n.TitleEn, n.TitleAr, n.BodyEn, n.BodyAr, n.ReferenceId, n.IsRead, n.CreatedAtUtc))
            .ToListAsync(cancellationToken);
    }

    public async Task MarkReadAsync(Guid userId, Guid notificationId, CancellationToken cancellationToken = default)
    {
        var item = await _db.NotificationLogs
            .FirstOrDefaultAsync(n => n.Id == notificationId && n.UserId == userId, cancellationToken)
            ?? throw DomainException.NotFound("notification-not-found", "Notification not found.");

        if (!item.IsRead)
        {
            item.IsRead = true;
            await _db.SaveChangesAsync(cancellationToken);
        }
    }
}
