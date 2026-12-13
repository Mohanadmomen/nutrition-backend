using System.Collections.Concurrent;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Nutrition.Application.Common.Interfaces;
using Nutrition.Domain.Entities;
using Nutrition.Domain.Enums;
using Nutrition.Domain.Exceptions;

namespace Nutrition.Application.Doctors;

public interface IDoctorSlotService
{
    Task<IReadOnlyList<DoctorSlotDto>> GetMySlotsAsync(Guid doctorId, DateTime? fromUtc, DateTime? toUtc, CancellationToken cancellationToken = default);
    Task<DoctorSlotDto> CreateSlotAsync(Guid doctorId, CreateSlotRequest request, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<DoctorSlotDto>> CreateBulkSlotsAsync(Guid doctorId, CreateBulkSlotsRequest request, CancellationToken cancellationToken = default);
    Task CancelSlotAsync(Guid doctorId, Guid slotId, CancellationToken cancellationToken = default);
}

public sealed class DoctorSlotService : IDoctorSlotService
{
    // Per-doctor lock prevents concurrent requests from inserting overlapping slots.
    private static readonly ConcurrentDictionary<Guid, SemaphoreSlim> DoctorLocks = new();

    private readonly IAppDbContext _db;
    private readonly IClock _clock;
    private readonly IValidator<CreateSlotRequest> _slotValidator;
    private readonly IValidator<CreateBulkSlotsRequest> _bulkValidator;

    public DoctorSlotService(
        IAppDbContext db,
        IClock clock,
        IValidator<CreateSlotRequest> slotValidator,
        IValidator<CreateBulkSlotsRequest> bulkValidator)
    {
        _db = db;
        _clock = clock;
        _slotValidator = slotValidator;
        _bulkValidator = bulkValidator;
    }

    public async Task<IReadOnlyList<DoctorSlotDto>> GetMySlotsAsync(
        Guid doctorId,
        DateTime? fromUtc,
        DateTime? toUtc,
        CancellationToken cancellationToken = default)
    {
        await EnsureApprovedDoctorAsync(doctorId, cancellationToken);

        var query = _db.DoctorAvailabilitySlots
            .AsNoTracking()
            .Where(s => s.DoctorId == doctorId);

        if (fromUtc.HasValue)
        {
            query = query.Where(s => s.StartAtUtc >= fromUtc.Value);
        }

        if (toUtc.HasValue)
        {
            query = query.Where(s => s.StartAtUtc <= toUtc.Value);
        }

        return await query
            .OrderBy(s => s.StartAtUtc)
            .Select(s => new DoctorSlotDto(s.Id, s.DoctorId, s.StartAtUtc, s.EndAtUtc, s.IsCancelledByDoctor))
            .ToListAsync(cancellationToken);
    }

    public async Task<DoctorSlotDto> CreateSlotAsync(
        Guid doctorId,
        CreateSlotRequest request,
        CancellationToken cancellationToken = default)
    {
        var validation = await _slotValidator.ValidateAsync(request, cancellationToken);
        if (!validation.IsValid)
        {
            var errors = validation.Errors
                .GroupBy(e => e.PropertyName)
                .ToDictionary(g => g.Key, g => g.Select(e => e.ErrorMessage).ToArray());
            throw DomainException.BadRequest("validation-error", "One or more validation errors occurred.", errors);
        }

        await EnsureApprovedDoctorAsync(doctorId, cancellationToken);

        var now = _clock.UtcNow;
        var startUtc = DateTime.SpecifyKind(request.StartAtUtc, DateTimeKind.Utc);
        var endUtc = DateTime.SpecifyKind(request.EndAtUtc, DateTimeKind.Utc);

        if (startUtc <= now)
        {
            throw DomainException.BadRequest("slot-in-past", "Availability slots must start in the future.");
        }

        var doctorLock = DoctorLocks.GetOrAdd(doctorId, _ => new SemaphoreSlim(1, 1));
        await doctorLock.WaitAsync(cancellationToken);
        try
        {
            var hasOverlap = await _db.DoctorAvailabilitySlots
                .AsNoTracking()
                .AnyAsync(s => s.DoctorId == doctorId
                               && !s.IsCancelledByDoctor
                               && s.StartAtUtc < endUtc
                               && startUtc < s.EndAtUtc,
                    cancellationToken);

            if (hasOverlap)
            {
                throw DomainException.Conflict(
                    "slot-overlap",
                    "This time slot overlaps with an existing active slot on your schedule.");
            }

            var slot = new DoctorAvailabilitySlot
            {
                Id = Guid.NewGuid(),
                DoctorId = doctorId,
                StartAtUtc = startUtc,
                EndAtUtc = endUtc,
                IsCancelledByDoctor = false,
                CreatedAtUtc = now
            };

            _db.DoctorAvailabilitySlots.Add(slot);
            await _db.SaveChangesAsync(cancellationToken);

            return new DoctorSlotDto(slot.Id, slot.DoctorId, slot.StartAtUtc, slot.EndAtUtc, slot.IsCancelledByDoctor);
        }
        finally
        {
            doctorLock.Release();
        }
    }

    public async Task<IReadOnlyList<DoctorSlotDto>> CreateBulkSlotsAsync(
        Guid doctorId,
        CreateBulkSlotsRequest request,
        CancellationToken cancellationToken = default)
    {
        var validation = await _bulkValidator.ValidateAsync(request, cancellationToken);
        if (!validation.IsValid)
        {
            var errors = validation.Errors
                .GroupBy(e => e.PropertyName)
                .ToDictionary(g => g.Key, g => g.Select(e => e.ErrorMessage).ToArray());
            throw DomainException.BadRequest("validation-error", "One or more validation errors occurred.", errors);
        }

        await EnsureApprovedDoctorAsync(doctorId, cancellationToken);

        var now = _clock.UtcNow;
        var daySet = request.DaysOfWeek.ToHashSet();
        var candidates = new List<(DateTime StartUtc, DateTime EndUtc)>();

        for (var date = request.StartDateUtc; date <= request.EndDateUtc; date = date.AddDays(1))
        {
            if (!daySet.Contains((int)date.DayOfWeek))
            {
                continue;
            }

            var cursor = date.ToDateTime(request.SlotStartTimeUtc, DateTimeKind.Utc);
            for (var i = 0; i < request.SlotsPerDay; i++)
            {
                var end = cursor.AddMinutes(request.DurationMinutes);
                if (cursor > now)
                {
                    candidates.Add((cursor, end));
                }
                cursor = end.AddMinutes(request.GapMinutes);
            }
        }

        if (candidates.Count == 0)
        {
            throw DomainException.BadRequest("no-future-slots", "No future slots matched the selected dates and times.");
        }

        var doctorLock = DoctorLocks.GetOrAdd(doctorId, _ => new SemaphoreSlim(1, 1));
        await doctorLock.WaitAsync(cancellationToken);
        try
        {
            var minStart = candidates.Min(c => c.StartUtc);
            var maxEnd = candidates.Max(c => c.EndUtc);

            var existing = await _db.DoctorAvailabilitySlots
                .AsNoTracking()
                .Where(s => s.DoctorId == doctorId
                            && !s.IsCancelledByDoctor
                            && s.StartAtUtc < maxEnd
                            && s.EndAtUtc > minStart)
                .ToListAsync(cancellationToken);

            var created = new List<DoctorAvailabilitySlot>();
            foreach (var (startUtc, endUtc) in candidates)
            {
                if (existing.Any(s => s.Overlaps(startUtc, endUtc)))
                {
                    throw DomainException.Conflict(
                        "slot-overlap",
                        $"Generated slot starting at {startUtc:O} overlaps with an existing slot.");
                }

                var entity = new DoctorAvailabilitySlot
                {
                    Id = Guid.NewGuid(),
                    DoctorId = doctorId,
                    StartAtUtc = startUtc,
                    EndAtUtc = endUtc,
                    IsCancelledByDoctor = false,
                    CreatedAtUtc = now
                };
                created.Add(entity);
                existing.Add(entity);
            }

            _db.DoctorAvailabilitySlots.AddRange(created);
            await _db.SaveChangesAsync(cancellationToken);

            return created
                .OrderBy(s => s.StartAtUtc)
                .Select(s => new DoctorSlotDto(s.Id, s.DoctorId, s.StartAtUtc, s.EndAtUtc, s.IsCancelledByDoctor))
                .ToList();
        }
        finally
        {
            doctorLock.Release();
        }
    }

    public async Task CancelSlotAsync(Guid doctorId, Guid slotId, CancellationToken cancellationToken = default)
    {
        await EnsureApprovedDoctorAsync(doctorId, cancellationToken);

        var slot = await _db.DoctorAvailabilitySlots
            .FirstOrDefaultAsync(s => s.Id == slotId && s.DoctorId == doctorId, cancellationToken)
            ?? throw DomainException.NotFound("slot-not-found", "Slot was not found.");

        if (slot.IsCancelledByDoctor)
        {
            return;
        }

        var now = _clock.UtcNow;
        var hasActiveBooking = await _db.Bookings
            .AsNoTracking()
            .AnyAsync(b => b.DoctorAvailabilitySlotId == slotId
                           && (b.Status == BookingStatus.AwaitingReview
                               || b.Status == BookingStatus.Confirmed
                               || b.Status == BookingStatus.Completed
                               || (b.Status == BookingStatus.Held
                                   && b.HoldExpiresAtUtc != null
                                   && b.HoldExpiresAtUtc > now)),
                cancellationToken);

        if (hasActiveBooking)
        {
            throw DomainException.Conflict(
                "slot-has-active-booking",
                "Cannot cancel a slot that has an active hold or booking.");
        }

        slot.IsCancelledByDoctor = true;
        await _db.SaveChangesAsync(cancellationToken);
    }

    private async Task EnsureApprovedDoctorAsync(Guid doctorId, CancellationToken cancellationToken)
    {
        var profile = await _db.DoctorProfiles
            .AsNoTracking()
            .FirstOrDefaultAsync(d => d.UserId == doctorId, cancellationToken);

        if (profile is null || profile.ApprovalStatus != ApprovalStatus.Approved)
        {
            throw DomainException.Forbidden(
                "doctor-not-approved",
                "Only approved doctors can manage availability slots.");
        }
    }
}
