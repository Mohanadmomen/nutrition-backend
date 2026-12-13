using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Nutrition.Application.Common.Interfaces;
using Nutrition.Application.Common.Models;
using Nutrition.Domain.Entities;
using Nutrition.Domain.Enums;
using Nutrition.Domain.Exceptions;
using Nutrition.Domain.Services;

namespace Nutrition.Application.Bookings;

public interface IDoctorBookingService
{
    Task<PagedResult<BookingListItemDto>> GetDoctorBookingsAsync(Guid doctorId, BookingStatus? status, int page, int pageSize, CancellationToken cancellationToken = default);
    Task<BookingListItemDto> SetGoogleMeetUrlAsync(Guid doctorId, Guid bookingId, SetMeetLinkRequest request, CancellationToken cancellationToken = default);
    Task<BookingListItemDto> CompleteBookingAsync(Guid doctorId, Guid bookingId, CancellationToken cancellationToken = default);
    Task<BookingListItemDto> CancelByDoctorAsync(Guid doctorId, Guid bookingId, CancelBookingRequest request, CancellationToken cancellationToken = default);
}

public sealed class DoctorBookingService : IDoctorBookingService
{
    private readonly IAppDbContext _db;
    private readonly IIdentityAuthStore _identityStore;
    private readonly IClock _clock;
    private readonly IValidator<SetMeetLinkRequest> _meetValidator;
    private readonly IValidator<CancelBookingRequest> _cancelValidator;

    public DoctorBookingService(
        IAppDbContext db,
        IIdentityAuthStore identityStore,
        IClock clock,
        IValidator<SetMeetLinkRequest> meetValidator,
        IValidator<CancelBookingRequest> cancelValidator)
    {
        _db = db;
        _identityStore = identityStore;
        _clock = clock;
        _meetValidator = meetValidator;
        _cancelValidator = cancelValidator;
    }

    public async Task<PagedResult<BookingListItemDto>> GetDoctorBookingsAsync(
        Guid doctorId,
        BookingStatus? status,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        await EnsureApprovedDoctorAsync(doctorId, cancellationToken);

        var (safePage, safeSize) = PagedResult<BookingListItemDto>.Normalize(page, pageSize);

        var query = _db.Bookings
            .AsNoTracking()
            .Where(b => b.DoctorId == doctorId);

        if (status.HasValue)
        {
            query = query.Where(b => b.Status == status.Value);
        }

        var totalCount = await query.CountAsync(cancellationToken);
        var rows = await query
            .OrderByDescending(b => b.SessionStartAtUtc)
            .Skip((safePage - 1) * safeSize)
            .Take(safeSize)
            .ToListAsync(cancellationToken);

        if (rows.Count == 0)
        {
            return new PagedResult<BookingListItemDto>([], safePage, safeSize, totalCount, false);
        }

        var userIds = rows.SelectMany(r => new[] { r.DoctorId, r.PatientId }).Distinct();
        var users = await _identityStore.GetActiveUsersByIdsAsync(userIds, cancellationToken);
        var specialty = await _db.DoctorProfiles
            .AsNoTracking()
            .Where(d => d.UserId == doctorId)
            .Select(d => d.Specialty)
            .FirstOrDefaultAsync(cancellationToken) ?? string.Empty;

        var items = rows.Select(b => Map(b, users, specialty)).ToList();
        return new PagedResult<BookingListItemDto>(items, safePage, safeSize, totalCount, safePage * safeSize < totalCount);
    }

    public async Task<BookingListItemDto> SetGoogleMeetUrlAsync(
        Guid doctorId,
        Guid bookingId,
        SetMeetLinkRequest request,
        CancellationToken cancellationToken = default)
    {
        var validation = await _meetValidator.ValidateAsync(request, cancellationToken);
        if (!validation.IsValid)
        {
            var errors = validation.Errors
                .GroupBy(e => e.PropertyName)
                .ToDictionary(g => g.Key, g => g.Select(e => e.ErrorMessage).ToArray());
            throw DomainException.BadRequest("validation-error", "Invalid Google Meet URL.", errors);
        }

        await EnsureApprovedDoctorAsync(doctorId, cancellationToken);

        var booking = await _db.Bookings
            .FirstOrDefaultAsync(b => b.Id == bookingId && b.DoctorId == doctorId, cancellationToken)
            ?? throw DomainException.NotFound("booking-not-found", "Booking was not found.");

        if (booking.Status != BookingStatus.Confirmed)
        {
            throw DomainException.Conflict(
                "meet-link-requires-confirmed",
                "Google Meet link can only be set on confirmed bookings.");
        }

        booking.GoogleMeetUrl = request.GoogleMeetUrl.Trim();
        booking.UpdatedAtUtc = _clock.UtcNow;
        await _db.SaveChangesAsync(cancellationToken);

        return await MapSingleAsync(booking, cancellationToken);
    }

    public async Task<BookingListItemDto> CompleteBookingAsync(
        Guid doctorId,
        Guid bookingId,
        CancellationToken cancellationToken = default)
    {
        await EnsureApprovedDoctorAsync(doctorId, cancellationToken);

        var booking = await _db.Bookings
            .FirstOrDefaultAsync(b => b.Id == bookingId && b.DoctorId == doctorId, cancellationToken)
            ?? throw DomainException.NotFound("booking-not-found", "Booking was not found.");

        if (booking.Status != BookingStatus.Confirmed)
        {
            throw DomainException.Conflict("booking-not-confirmed", "Only confirmed bookings can be marked completed.");
        }

        var now = _clock.UtcNow;
        if (now < booking.SessionStartAtUtc)
        {
            throw DomainException.Conflict(
                "session-not-started",
                "Cannot mark a session completed before its scheduled start time.");
        }

        if (string.IsNullOrWhiteSpace(booking.GoogleMeetUrl))
        {
            throw DomainException.Conflict(
                "meet-link-missing",
                "Please add the Google Meet link before marking the session completed.");
        }

        booking.Status = BookingStatus.Completed;
        booking.UpdatedAtUtc = now;
        await _db.SaveChangesAsync(cancellationToken);

        return await MapSingleAsync(booking, cancellationToken);
    }

    public async Task<BookingListItemDto> CancelByDoctorAsync(
        Guid doctorId,
        Guid bookingId,
        CancelBookingRequest request,
        CancellationToken cancellationToken = default)
    {
        var validation = await _cancelValidator.ValidateAsync(request, cancellationToken);
        if (!validation.IsValid)
        {
            var errors = validation.Errors
                .GroupBy(e => e.PropertyName)
                .ToDictionary(g => g.Key, g => g.Select(e => e.ErrorMessage).ToArray());
            throw DomainException.BadRequest("validation-error", "Cancellation reason is required.", errors);
        }

        await EnsureApprovedDoctorAsync(doctorId, cancellationToken);

        var booking = await _db.Bookings
            .FirstOrDefaultAsync(b => b.Id == bookingId && b.DoctorId == doctorId, cancellationToken)
            ?? throw DomainException.NotFound("booking-not-found", "Booking was not found.");

        if (booking.Status != BookingStatus.Confirmed)
        {
            throw DomainException.Conflict(
                "booking-cannot-be-cancelled",
                "Doctors can only cancel confirmed bookings.");
        }

        var now = _clock.UtcNow;
        var eligibility = RefundCalculator.CalculateForDoctorCancellation(booking.Status);

        booking.Status = BookingStatus.Cancelled;
        booking.CancelledByRole = UserRoles.Doctor;
        booking.CancellationReason = request.Reason.Trim();
        booking.CancelledAtUtc = now;
        booking.RefundEligibility = eligibility;
        booking.UpdatedAtUtc = now;

        // Doctor cancellation ALWAYS triggers full refund and voids commission/payable.
        var voidable = await _db.LedgerEntries
            .Where(l => l.BookingId == booking.Id
                        && !l.IsVoided
                        && (l.EntryType == LedgerEntryType.CommissionEarned
                            || l.EntryType == LedgerEntryType.DoctorPayable))
            .ToListAsync(cancellationToken);

        foreach (var entry in voidable)
        {
            entry.IsVoided = true;
            entry.VoidReason = "Doctor cancelled confirmed session";
        }

        var refundExists = await _db.LedgerEntries
            .AnyAsync(l => l.BookingId == booking.Id && l.EntryType == LedgerEntryType.RefundDue, cancellationToken);

        if (!refundExists)
        {
            _db.LedgerEntries.Add(new LedgerEntry
            {
                Id = Guid.NewGuid(),
                BookingId = booking.Id,
                DoctorId = booking.DoctorId,
                PatientId = booking.PatientId,
                EntryType = LedgerEntryType.RefundDue,
                Amount = booking.GrossAmount,
                IsVoided = false,
                Notes = "Doctor cancelled confirmed session",
                TriggeredByUserId = doctorId,
                RecordedByAdminId = null,
                CreatedAtUtc = now
            });
        }

        await _db.SaveChangesAsync(cancellationToken);
        return await MapSingleAsync(booking, cancellationToken);
    }

    private async Task EnsureApprovedDoctorAsync(Guid doctorId, CancellationToken cancellationToken)
    {
        var approved = await _db.DoctorProfiles
            .AsNoTracking()
            .AnyAsync(d => d.UserId == doctorId && d.ApprovalStatus == ApprovalStatus.Approved, cancellationToken);

        if (!approved)
        {
            throw DomainException.Forbidden("doctor-not-approved", "Only approved doctors can manage sessions.");
        }
    }

    private async Task<BookingListItemDto> MapSingleAsync(Booking booking, CancellationToken cancellationToken)
    {
        var users = await _identityStore.GetActiveUsersByIdsAsync(
            [booking.DoctorId, booking.PatientId],
            cancellationToken);
        var specialty = await _db.DoctorProfiles
            .AsNoTracking()
            .Where(d => d.UserId == booking.DoctorId)
            .Select(d => d.Specialty)
            .FirstOrDefaultAsync(cancellationToken) ?? string.Empty;
        return Map(booking, users, specialty);
    }

    private static BookingListItemDto Map(
        Booking b,
        Dictionary<Guid, PublicUserBasicInfo> users,
        string specialty) =>
        new(
            b.Id,
            b.BookingReference,
            b.Status.ToString(),
            b.DoctorId,
            users.TryGetValue(b.DoctorId, out var docUser) ? docUser.FullName : "Doctor",
            specialty,
            b.PatientId,
            users.TryGetValue(b.PatientId, out var patUser) ? patUser.FullName : "Patient",
            b.SessionStartAtUtc,
            b.SessionEndAtUtc,
            b.HoldExpiresAtUtc,
            b.GrossAmount,
            b.GoogleMeetUrl,
            b.RefundEligibility.ToString());
}
