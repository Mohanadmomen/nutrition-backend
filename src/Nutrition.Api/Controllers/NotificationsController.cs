using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Nutrition.Application.Common.Interfaces;
using Nutrition.Application.Notifications;

namespace Nutrition.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/v1/notifications")]
public sealed class NotificationsController : ControllerBase
{
    private readonly INotificationService _notificationService;
    private readonly ICurrentUserService _currentUser;

    public NotificationsController(INotificationService notificationService, ICurrentUserService currentUser)
    {
        _notificationService = notificationService;
        _currentUser = currentUser;
    }

    [HttpPost("device-token")]
    public async Task<IActionResult> RegisterToken([FromBody] RegisterPushTokenRequest request, CancellationToken ct)
    {
        await _notificationService.RegisterTokenAsync(_currentUser.UserId!.Value, request, ct);
        return NoContent();
    }

    [HttpGet]
    public Task<IReadOnlyList<NotificationDto>> GetInbox([FromQuery] int take = 50, CancellationToken ct = default) =>
        _notificationService.GetInboxAsync(_currentUser.UserId!.Value, take, ct);

    [HttpPost("{id:guid}/read")]
    public async Task<IActionResult> MarkRead(Guid id, CancellationToken ct)
    {
        await _notificationService.MarkReadAsync(_currentUser.UserId!.Value, id, ct);
        return NoContent();
    }
}
