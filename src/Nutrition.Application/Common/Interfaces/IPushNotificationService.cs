namespace Nutrition.Application.Common.Interfaces;

public interface IPushNotificationService
{
    Task SendToUserAsync(
        Guid userId,
        string type,
        string titleEn,
        string titleAr,
        string bodyEn,
        string bodyAr,
        Guid? referenceId = null,
        CancellationToken cancellationToken = default);
}
