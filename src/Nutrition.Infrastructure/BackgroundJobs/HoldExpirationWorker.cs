using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Nutrition.Application.Common.Interfaces;
using Nutrition.Domain.Enums;
using Nutrition.Infrastructure.Persistence;

namespace Nutrition.Infrastructure.BackgroundJobs;

public sealed class HoldExpirationWorker : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IClock _clock;
    private readonly ILogger<HoldExpirationWorker> _logger;

    public HoldExpirationWorker(
        IServiceScopeFactory scopeFactory,
        IClock clock,
        ILogger<HoldExpirationWorker> logger)
    {
        _scopeFactory = scopeFactory;
        _clock = clock;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(1));
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                await ExpireStaleHoldsOnceAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error while expiring stale booking holds.");
            }
        }
    }

    /// <summary>
    /// Expires ONLY Held (0) bookings whose 30-minute hold elapsed AND have no ManualPayment uploaded.
    /// Bookings in AwaitingReview (1) or with an uploaded payment are NEVER expired automatically.
    /// </summary>
    public async Task<int> ExpireStaleHoldsOnceAsync(CancellationToken cancellationToken = default)
    {
        using var scope = _scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var now = _clock.UtcNow;

        var expiredCount = await db.Bookings
            .Where(b => b.Status == BookingStatus.Held
                        && b.HoldExpiresAtUtc != null
                        && b.HoldExpiresAtUtc <= now
                        && !db.ManualPayments.Any(p => p.BookingId == b.Id))
            .ExecuteUpdateAsync(setters => setters
                    .SetProperty(b => b.Status, BookingStatus.Expired)
                    .SetProperty(b => b.HoldExpiresAtUtc, (DateTime?)null)
                    .SetProperty(b => b.UpdatedAtUtc, now),
                cancellationToken);

        if (expiredCount > 0)
        {
            _logger.LogInformation("Expired {Count} overdue booking holds.", expiredCount);
        }

        return expiredCount;
    }
}
