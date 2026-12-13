using Microsoft.EntityFrameworkCore;
using Nutrition.Application.Bookings;
using Nutrition.Application.Common.Interfaces;
using Nutrition.Domain.Enums;

namespace Nutrition.Application.Ledger;

public interface ILedgerQueryService
{
    Task<DoctorEarningsSummaryDto> GetDoctorEarningsAsync(Guid doctorId, CancellationToken cancellationToken = default);
}

public sealed class LedgerQueryService : ILedgerQueryService
{
    private readonly IAppDbContext _db;

    public LedgerQueryService(IAppDbContext db)
    {
        _db = db;
    }

    public async Task<DoctorEarningsSummaryDto> GetDoctorEarningsAsync(
        Guid doctorId,
        CancellationToken cancellationToken = default)
    {
        var entries = await _db.LedgerEntries
            .AsNoTracking()
            .Where(l => l.DoctorId == doctorId)
            .OrderByDescending(l => l.CreatedAtUtc)
            .ToListAsync(cancellationToken);

        var totalCommission = entries
            .Where(e => e.EntryType == LedgerEntryType.CommissionEarned && !e.IsVoided)
            .Sum(e => e.Amount);

        var totalPayable = entries
            .Where(e => e.EntryType == LedgerEntryType.DoctorPayable && !e.IsVoided)
            .Sum(e => e.Amount);

        var totalPaidOut = entries
            .Where(e => e.EntryType == LedgerEntryType.DoctorPayoutPaid && !e.IsVoided)
            .Sum(e => e.Amount);

        var totalGross = totalCommission + totalPayable;
        var netOwed = Math.Max(0m, totalPayable - totalPaidOut);

        var items = entries.Take(50).Select(e => new DoctorLedgerItemDto(
            e.Id,
            e.BookingId,
            e.EntryType.ToString(),
            e.Amount,
            e.IsVoided,
            e.VoidReason,
            e.ExternalTransferReference,
            e.CreatedAtUtc)).ToList();

        return new DoctorEarningsSummaryDto(totalGross, totalCommission, netOwed, totalPaidOut, items);
    }
}
