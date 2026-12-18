using System.Security.Cryptography;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Nutrition.Application.Common.Interfaces;
using Nutrition.Application.Common.Models;
using Nutrition.Application.Common.Options;
using Nutrition.Domain.Entities;
using Nutrition.Domain.Enums;
using Nutrition.Domain.Exceptions;
using Nutrition.Domain.Services;

namespace Nutrition.Application.Bookings;

public interface IBookingService
{
    Task<BookingDetailDto> CreateHoldAsync(Guid patientId, HoldSlotRequest request, CancellationToken cancellationToken = default);
    Task<PagedResult<BookingListItemDto>> GetMyBookingsAsync(Guid patientId, BookingStatus? status, int page, int pageSize, CancellationToken cancellationToken = default);
    Task<BookingDetailDto> GetBookingDetailAsync(Guid patientId, Guid bookingId, CancellationToken cancellationToken = default);
    Task<BookingDetailDto> CancelByPatientAsync(Guid patientId, Guid bookingId, CancelBookingRequest request, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<PatientPaymentTrackItemDto>> GetMyPaymentsAsync(Guid patientId, CancellationToken cancellationToken = default);
}

public sealed class BookingService : IBookingService
{
    private const string DefaultCommissionRateKey = "DefaultCommissionRate";

    private readonly IAppDbContext _db;
    private readonly IIdentityAuthStore _identityStore;
    private readonly IClock _clock;
    private readonly CommissionOptions _commissionOptions;
    private readonly ManualPaymentOptions _paymentOptions;
    private readonly IValidator<HoldSlotRequest> _holdValidator;
    private readonly IValidator<CancelBookingRequest> _cancelValidator;

    public BookingService(
        IAppDbContext db,
        IIdentityAuthStore identityStore,
        IClock clock,
        IOptions<CommissionOptions> commissionOptions,
        IOptions<ManualPaymentOptions> paymentOptions,
        IValidator<HoldSlotRequest> holdValidator,
        IValidator<CancelBookingRequest> cancelValidator)
    {
        _db = db;
        _identityStore = identityStore;
        _clock = clock;
        _commissionOptions = commissionOptions.Value;
        _paymentOptions = paymentOptions.Value;
        _holdValidator = holdValidator;
        _cancelValidator = cancelValidator;
    }

    public async Task<BookingDetailDto> CreateHoldAsync(
        Guid patientId,
        HoldSlotRequest request,
        CancellationToken cancellationToken = default)
    {
        await ValidateOrThrowAsync(_holdValidator, request, cancellationToken);

        var now = _clock.UtcNow;

        var slot = await _db.DoctorAvailabilitySlots
            .AsNoTracking()
            .FirstOrDefaultAsync(s => s.Id == request.SlotId && !s.IsCancelledByDoctor, cancellationToken);

        if (slot is null)
        {
            throw DomainException.NotFound("slot-not-found", "The selected slot is no longer available.");
        }

        if (slot.StartAtUtc <= now)
        {
            throw DomainException.BadRequest("slot-in-past", "Cannot book a slot in the past.");
        }

        var doctor = await _db.DoctorProfiles
            .AsNoTracking()
            .FirstOrDefaultAsync(
                d => d.UserId == slot.DoctorId && d.ApprovalStatus == ApprovalStatus.Approved,
                cancellationToken);

        if (doctor is null)
        {
            throw DomainException.NotFound("doctor-not-available", "This doctor is not currently available for booking.");
        }

        // Inline stale-hold cleanup: expire any overdue Held booking on this slot immediately
        // so patients don't wait for HoldExpirationWorker's next tick.
        var staleHolds = await _db.Bookings
            .Where(b => b.DoctorAvailabilitySlotId == slot.Id
                        && b.Status == BookingStatus.Held
                        && b.HoldExpiresAtUtc != null
                        && b.HoldExpiresAtUtc <= now)
            .ToListAsync(cancellationToken);

        if (staleHolds.Count > 0)
        {
            foreach (var stale in staleHolds)
            {
                stale.Status = BookingStatus.Expired;
                stale.HoldExpiresAtUtc = null;
                stale.UpdatedAtUtc = now;
            }
            await _db.SaveChangesAsync(cancellationToken);
        }

        // Fast-path pre-check; SQL Server's UX_Bookings_ActiveSlot is the atomic final referee.
        var activeExists = await _db.Bookings
            .AsNoTracking()
            .AnyAsync(b => b.DoctorAvailabilitySlotId == slot.Id
                           && (b.Status == BookingStatus.Held
                               || b.Status == BookingStatus.AwaitingReview
                               || b.Status == BookingStatus.Confirmed
                               || b.Status == BookingStatus.Completed),
                cancellationToken);

        if (activeExists)
        {
            throw DomainException.Conflict("slot-already-held", "This time slot is currently held or already booked.");
        }

        var commissionRate = await GetCurrentCommissionRateAsync(cancellationToken);
        var breakdown = CommissionCalculator.Calculate(doctor.SessionPriceEgp, commissionRate);

        var booking = new Booking
        {
            Id = Guid.NewGuid(),
            BookingReference = GenerateBookingReference(now),
            PatientId = patientId,
            DoctorId = doctor.UserId,
            DoctorAvailabilitySlotId = slot.Id,
            Status = BookingStatus.Held,
            SessionStartAtUtc = slot.StartAtUtc,
            SessionEndAtUtc = slot.EndAtUtc,
            HoldExpiresAtUtc = now.AddMinutes(_paymentOptions.HoldDurationMinutes),
            SessionPriceSnapshot = breakdown.GrossAmount,
            CommissionRateSnapshot = breakdown.CommissionRate,
            GrossAmount = breakdown.GrossAmount,
            CommissionAmount = breakdown.CommissionAmount,
            DoctorNetAmount = breakdown.DoctorNetAmount,
            RefundEligibility = RefundEligibility.None,
            CreatedAtUtc = now,
            UpdatedAtUtc = now
        };

        _db.Bookings.Add(booking);
        try
        {
            await _db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (IsUniqueConstraintViolation(ex))
        {
            throw DomainException.Conflict("slot-already-held", "This time slot was just reserved by another patient.");
        }

        return await BuildDetailDtoAsync(booking, doctor.Specialty, cancellationToken);
    }

    public async Task<PagedResult<BookingListItemDto>> GetMyBookingsAsync(
        Guid patientId,
        BookingStatus? status,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        var (safePage, safeSize) = PagedResult<BookingListItemDto>.Normalize(page, pageSize);

        var query = _db.Bookings
            .AsNoTracking()
            .Where(b => b.PatientId == patientId);

        if (status.HasValue)
        {
            query = query.Where(b => b.Status == status.Value);
        }

        var totalCount = await query.CountAsync(cancellationToken);
        var rows = await query
            .OrderByDescending(b => b.CreatedAtUtc)
            .Skip((safePage - 1) * safeSize)
            .Take(safeSize)
            .ToListAsync(cancellationToken);

        if (rows.Count == 0)
        {
            return new PagedResult<BookingListItemDto>([], safePage, safeSize, totalCount, false);
        }

        var userIds = rows.SelectMany(r => new[] { r.DoctorId, r.PatientId }).Distinct();
        var users = await _identityStore.GetActiveUsersByIdsAsync(userIds, cancellationToken);
        var doctorIds = rows.Select(r => r.DoctorId).Distinct().ToList();
        var specialties = await _db.DoctorProfiles
            .AsNoTracking()
            .Where(d => doctorIds.Contains(d.UserId))
            .ToDictionaryAsync(d => d.UserId, d => d.Specialty, cancellationToken);

        var items = rows.Select(b => new BookingListItemDto(
            b.Id,
            b.BookingReference,
            b.Status.ToString(),
            b.DoctorId,
            users.TryGetValue(b.DoctorId, out var docUser) ? docUser.FullName : "Doctor",
            specialties.TryGetValue(b.DoctorId, out var spec) ? spec : string.Empty,
            b.PatientId,
            users.TryGetValue(b.PatientId, out var patUser) ? patUser.FullName : "Patient",
            b.SessionStartAtUtc,
            b.SessionEndAtUtc,
            b.HoldExpiresAtUtc,
            b.GrossAmount,
            b.IsMeetUrlVisibleToPatient ? b.GoogleMeetUrl : null,
            b.RefundEligibility.ToString())).ToList();

        return new PagedResult<BookingListItemDto>(items, safePage, safeSize, totalCount, safePage * safeSize < totalCount);
    }

    public async Task<BookingDetailDto> GetBookingDetailAsync(
        Guid patientId,
        Guid bookingId,
        CancellationToken cancellationToken = default)
    {
        var booking = await _db.Bookings
            .AsNoTracking()
            .FirstOrDefaultAsync(b => b.Id == bookingId && b.PatientId == patientId, cancellationToken)
            ?? throw DomainException.NotFound("booking-not-found", "Booking was not found.");

        var specialty = await _db.DoctorProfiles
            .AsNoTracking()
            .Where(d => d.UserId == booking.DoctorId)
            .Select(d => d.Specialty)
            .FirstOrDefaultAsync(cancellationToken) ?? string.Empty;

        return await BuildDetailDtoAsync(booking, specialty, cancellationToken);
    }

    public async Task<BookingDetailDto> CancelByPatientAsync(
        Guid patientId,
        Guid bookingId,
        CancelBookingRequest request,
        CancellationToken cancellationToken = default)
    {
        await ValidateOrThrowAsync(_cancelValidator, request, cancellationToken);

        var booking = await _db.Bookings
            .FirstOrDefaultAsync(b => b.Id == bookingId && b.PatientId == patientId, cancellationToken)
            ?? throw DomainException.NotFound("booking-not-found", "Booking was not found.");

        if (booking.Status == BookingStatus.AwaitingReview)
        {
            throw DomainException.Conflict(
                "cannot-cancel-awaiting-review",
                "Cannot cancel while your payment proof is under admin review.");
        }

        if (booking.Status is not (BookingStatus.Held or BookingStatus.Confirmed))
        {
            throw DomainException.Conflict(
                "booking-cannot-be-cancelled",
                $"Bookings in status '{booking.Status}' cannot be cancelled.");
        }

        var now = _clock.UtcNow;
        var eligibility = RefundCalculator.CalculateForPatientCancellation(
            booking.Status,
            booking.SessionStartAtUtc,
            now);

        booking.Status = BookingStatus.Cancelled;
        booking.HoldExpiresAtUtc = null;
        booking.CancelledByRole = UserRoles.Patient;
        booking.CancellationReason = request.Reason.Trim();
        booking.CancelledAtUtc = now;
        booking.RefundEligibility = eligibility;
        booking.UpdatedAtUtc = now;

        if (eligibility == RefundEligibility.Full)
        {
            await VoidDoctorPayableAndCreateRefundDueAsync(
                booking,
                patientId,
                "Patient cancelled 24+ hours before session",
                now,
                cancellationToken);
        }

        await _db.SaveChangesAsync(cancellationToken);

        var specialty = await _db.DoctorProfiles
            .AsNoTracking()
            .Where(d => d.UserId == booking.DoctorId)
            .Select(d => d.Specialty)
            .FirstOrDefaultAsync(cancellationToken) ?? string.Empty;

        return await BuildDetailDtoAsync(booking, specialty, cancellationToken);
    }

    internal async Task VoidDoctorPayableAndCreateRefundDueAsync(
        Booking booking,
        Guid triggeredByUserId,
        string voidReason,
        DateTime now,
        CancellationToken cancellationToken)
    {
        var voidableEntries = await _db.LedgerEntries
            .Where(l => l.BookingId == booking.Id
                        && !l.IsVoided
                        && (l.EntryType == LedgerEntryType.CommissionEarned
                            || l.EntryType == LedgerEntryType.DoctorPayable))
            .ToListAsync(cancellationToken);

        foreach (var entry in voidableEntries)
        {
            entry.IsVoided = true;
            entry.VoidReason = voidReason;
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
                Notes = voidReason,
                TriggeredByUserId = triggeredByUserId,
                RecordedByAdminId = null,
                CreatedAtUtc = now
            });
        }
    }

    private async Task<BookingDetailDto> BuildDetailDtoAsync(
        Booking booking,
        string doctorSpecialty,
        CancellationToken cancellationToken)
    {
        var users = await _identityStore.GetActiveUsersByIdsAsync(
            [booking.DoctorId, booking.PatientId],
            cancellationToken);

        var payment = await _db.ManualPayments
            .AsNoTracking()
            .FirstOrDefaultAsync(p => p.BookingId == booking.Id, cancellationToken);

        var hasReview = await _db.DoctorReviews
            .AsNoTracking()
            .AnyAsync(r => r.BookingId == booking.Id, cancellationToken);

        var now = _clock.UtcNow;
        var canCancelFullRefund =
            booking.Status == BookingStatus.Confirmed
            && RefundCalculator.CalculateForPatientCancellation(booking.Status, booking.SessionStartAtUtc, now)
                == RefundEligibility.Full;

        var canReview = booking.Status == BookingStatus.Completed && !hasReview;

        var refundEntries = await _db.LedgerEntries
            .AsNoTracking()
            .Where(l => l.BookingId == booking.Id
                        && !l.IsVoided
                        && (l.EntryType == LedgerEntryType.RefundDue || l.EntryType == LedgerEntryType.RefundPaid))
            .ToListAsync(cancellationToken);

        var refundDue = refundEntries.FirstOrDefault(l => l.EntryType == LedgerEntryType.RefundDue);
        var refundPaid = refundEntries.FirstOrDefault(l => l.EntryType == LedgerEntryType.RefundPaid);
        var refundStatus = refundPaid is not null
            ? "Paid"
            : refundDue is not null
                ? "Pending"
                : "None";

        return new BookingDetailDto(
            booking.Id,
            booking.BookingReference,
            booking.Status.ToString(),
            booking.DoctorId,
            users.TryGetValue(booking.DoctorId, out var docUser) ? docUser.FullName : "Doctor",
            doctorSpecialty,
            booking.PatientId,
            users.TryGetValue(booking.PatientId, out var patUser) ? patUser.FullName : "Patient",
            booking.SessionStartAtUtc,
            booking.SessionEndAtUtc,
            booking.HoldExpiresAtUtc,
            booking.GrossAmount,
            booking.IsMeetUrlVisibleToPatient ? booking.GoogleMeetUrl : null,
            booking.RefundEligibility.ToString(),
            booking.CancellationReason,
            payment is null
                ? null
                : new ManualPaymentSummaryDto(
                    payment.Id,
                    payment.Method.ToString(),
                    payment.ReferenceNumber,
                    payment.SubmittedAmount,
                    payment.ReviewStatus.ToString(),
                    payment.RejectionReason,
                    payment.SubmittedAtUtc,
                    $"/api/v1/files/{payment.ScreenshotFileId}"),
            canCancelFullRefund,
            canReview,
            refundStatus,
            refundPaid?.Amount ?? refundDue?.Amount,
            refundPaid?.ExternalTransferReference,
            refundPaid?.CreatedAtUtc);
    }

    public async Task<IReadOnlyList<PatientPaymentTrackItemDto>> GetMyPaymentsAsync(
        Guid patientId,
        CancellationToken cancellationToken = default)
    {
        var bookings = await _db.Bookings
            .AsNoTracking()
            .Where(b => b.PatientId == patientId)
            .OrderByDescending(b => b.CreatedAtUtc)
            .Take(50)
            .ToListAsync(cancellationToken);

        if (bookings.Count == 0)
        {
            return [];
        }

        var bookingIds = bookings.Select(b => b.Id).ToList();
        var doctorIds = bookings.Select(b => b.DoctorId).Distinct().ToList();

        var doctors = await _identityStore.GetActiveUsersByIdsAsync(doctorIds, cancellationToken);
        var specialties = await _db.DoctorProfiles
            .AsNoTracking()
            .Where(d => doctorIds.Contains(d.UserId))
            .ToDictionaryAsync(d => d.UserId, d => d.Specialty, cancellationToken);

        var payments = await _db.ManualPayments
            .AsNoTracking()
            .Where(p => bookingIds.Contains(p.BookingId))
            .ToDictionaryAsync(p => p.BookingId, cancellationToken);

        var refundEntries = await _db.LedgerEntries
            .AsNoTracking()
            .Where(l => bookingIds.Contains(l.BookingId)
                        && !l.IsVoided
                        && (l.EntryType == LedgerEntryType.RefundDue || l.EntryType == LedgerEntryType.RefundPaid))
            .ToListAsync(cancellationToken);

        var refundDueLookup = refundEntries
            .Where(l => l.EntryType == LedgerEntryType.RefundDue)
            .GroupBy(l => l.BookingId)
            .ToDictionary(g => g.Key, g => g.First());

        var refundPaidLookup = refundEntries
            .Where(l => l.EntryType == LedgerEntryType.RefundPaid)
            .GroupBy(l => l.BookingId)
            .ToDictionary(g => g.Key, g => g.First());

        return bookings.Select(b =>
        {
            doctors.TryGetValue(b.DoctorId, out var docUser);
            specialties.TryGetValue(b.DoctorId, out var specialty);
            payments.TryGetValue(b.Id, out var pay);
            refundDueLookup.TryGetValue(b.Id, out var refundDue);
            refundPaidLookup.TryGetValue(b.Id, out var refundPaid);

            var refundStatus = refundPaid is not null
                ? "Paid"
                : refundDue is not null
                    ? "Pending"
                    : "None";

            return new PatientPaymentTrackItemDto(
                b.Id,
                b.BookingReference,
                docUser?.FullName ?? "Doctor",
                specialty ?? string.Empty,
                b.SessionStartAtUtc,
                b.Status.ToString(),
                b.HoldExpiresAtUtc,
                b.GrossAmount,
                pay?.Method.ToString(),
                pay?.ReferenceNumber,
                pay?.SubmittedAmount,
                pay?.ReviewStatus.ToString(),
                pay?.RejectionReason,
                pay?.SubmittedAtUtc,
                pay is not null ? $"/api/v1/files/{pay.ScreenshotFileId}" : null,
                refundStatus,
                refundPaid?.Amount ?? refundDue?.Amount,
                refundPaid?.ExternalTransferReference,
                refundPaid?.CreatedAtUtc);
        }).ToList();
    }

    private async Task<decimal> GetCurrentCommissionRateAsync(CancellationToken cancellationToken)
    {
        var setting = await _db.SystemSettings
            .AsNoTracking()
            .FirstOrDefaultAsync(s => s.Key == DefaultCommissionRateKey, cancellationToken);

        if (setting is not null && decimal.TryParse(
                setting.Value,
                System.Globalization.NumberStyles.Number,
                System.Globalization.CultureInfo.InvariantCulture,
                out var parsed)
            && parsed is >= 0m and <= 1m)
        {
            return parsed;
        }

        return _commissionOptions.DefaultRate;
    }

    private static string GenerateBookingReference(DateTime now)
    {
        var suffix = Convert.ToHexString(RandomNumberGenerator.GetBytes(2));
        return $"NUT-{now:yyyyMMdd}-{suffix}";
    }

    internal static bool IsUniqueConstraintViolation(DbUpdateException ex)
    {
        var message = ex.InnerException?.Message ?? ex.Message;
        return message.Contains("2601", StringComparison.Ordinal)
               || message.Contains("2627", StringComparison.Ordinal)
               || message.Contains("UNIQUE", StringComparison.OrdinalIgnoreCase);
    }

    private static async Task ValidateOrThrowAsync<T>(
        IValidator<T> validator,
        T instance,
        CancellationToken cancellationToken)
    {
        var result = await validator.ValidateAsync(instance, cancellationToken);
        if (!result.IsValid)
        {
            var errors = result.Errors
                .GroupBy(e => e.PropertyName)
                .ToDictionary(g => g.Key, g => g.Select(e => e.ErrorMessage).ToArray());
            throw DomainException.BadRequest("validation-error", "One or more validation errors occurred.", errors);
        }
    }
}
