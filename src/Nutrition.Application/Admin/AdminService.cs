using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Nutrition.Application.Bookings;
using Nutrition.Application.Common.Interfaces;
using Nutrition.Domain.Entities;
using Nutrition.Domain.Enums;
using Nutrition.Domain.Exceptions;

namespace Nutrition.Application.Admin;

public interface IAdminService
{
    Task<AdminDashboardDto> GetDashboardAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyList<AdminDoctorQueueItemDto>> GetDoctorsQueueAsync(ApprovalStatus? status = null, CancellationToken cancellationToken = default);
    Task ApproveDoctorAsync(Guid adminId, Guid doctorId, string? ipAddress, CancellationToken cancellationToken = default);
    Task RejectDoctorAsync(Guid adminId, Guid doctorId, string reason, string? ipAddress, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<AdminOwnerQueueItemDto>> GetOwnersQueueAsync(ApprovalStatus? status = null, CancellationToken cancellationToken = default);
    Task ApproveOwnerAsync(Guid adminId, Guid ownerId, string? ipAddress, CancellationToken cancellationToken = default);
    Task RejectOwnerAsync(Guid adminId, Guid ownerId, string reason, string? ipAddress, CancellationToken cancellationToken = default);
    Task<Guid> CreatePreApprovedOwnerAsync(Guid adminId, CreatePreApprovedOwnerRequest request, string? ipAddress, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<AdminPaymentQueueItemDto>> GetPaymentsQueueAsync(PaymentReviewStatus? status = null, CancellationToken cancellationToken = default);
    Task ApprovePaymentAsync(Guid adminId, Guid paymentId, string? ipAddress, CancellationToken cancellationToken = default);
    Task RejectPaymentAsync(Guid adminId, Guid paymentId, string reason, string? ipAddress, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<BookingListItemDto>> GetBookingsAsync(BookingStatus? status = null, CancellationToken cancellationToken = default);
    Task CancelAndRefundBookingAsync(Guid adminId, Guid bookingId, string reason, string? ipAddress, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<AdminLedgerRowDto>> GetLedgerAsync(LedgerEntryType? type = null, CancellationToken cancellationToken = default);
    Task MarkDoctorPayoutPaidAsync(Guid adminId, Guid bookingId, MarkTransferPaidRequest request, string? ipAddress, CancellationToken cancellationToken = default);
    Task MarkRefundPaidAsync(Guid adminId, Guid bookingId, MarkTransferPaidRequest request, string? ipAddress, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<IdentityUserRecord>> GetUsersAsync(string? search = null, CancellationToken cancellationToken = default);
    Task SuspendUserAsync(Guid adminId, Guid userId, string? ipAddress, CancellationToken cancellationToken = default);
    Task ReactivateUserAsync(Guid adminId, Guid userId, string? ipAddress, CancellationToken cancellationToken = default);

    Task<decimal> GetDefaultCommissionRateAsync(CancellationToken cancellationToken = default);
    Task UpdateDefaultCommissionRateAsync(Guid adminId, decimal newRate, string? ipAddress, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<AdminAuditLogDto>> GetAuditLogsAsync(int take = 100, CancellationToken cancellationToken = default);
}

public sealed class AdminService : IAdminService
{
    private const string DefaultCommissionRateKey = "DefaultCommissionRate";

    private readonly IAppDbContext _db;
    private readonly IIdentityAuthStore _identityStore;
    private readonly IAuditLogger _audit;
    private readonly IPushNotificationService _notifications;
    private readonly IClock _clock;

    public AdminService(
        IAppDbContext db,
        IIdentityAuthStore identityStore,
        IAuditLogger audit,
        IPushNotificationService notifications,
        IClock clock)
    {
        _db = db;
        _identityStore = identityStore;
        _audit = audit;
        _notifications = notifications;
        _clock = clock;
    }

    public async Task<AdminDashboardDto> GetDashboardAsync(CancellationToken cancellationToken = default)
    {
        var pendingDoctors = await _db.DoctorProfiles.CountAsync(d => d.ApprovalStatus == ApprovalStatus.Pending, cancellationToken);
        var pendingOwners = await _db.RestaurantOwnerProfiles.CountAsync(o => o.ApprovalStatus == ApprovalStatus.Pending, cancellationToken);
        var pendingPayments = await _db.ManualPayments.CountAsync(p => p.ReviewStatus == PaymentReviewStatus.Pending, cancellationToken);

        var ledger = await _db.LedgerEntries.AsNoTracking().ToListAsync(cancellationToken);

        var received = ledger.Where(l => l.EntryType == LedgerEntryType.PaymentReceived && !l.IsVoided).Sum(l => l.Amount);
        var commission = ledger.Where(l => l.EntryType == LedgerEntryType.CommissionEarned && !l.IsVoided).Sum(l => l.Amount);
        var payable = ledger.Where(l => l.EntryType == LedgerEntryType.DoctorPayable && !l.IsVoided).Sum(l => l.Amount);
        var paidOut = ledger.Where(l => l.EntryType == LedgerEntryType.DoctorPayoutPaid && !l.IsVoided).Sum(l => l.Amount);
        var refundDue = ledger.Where(l => l.EntryType == LedgerEntryType.RefundDue && !l.IsVoided).Sum(l => l.Amount);
        var refundPaid = ledger.Where(l => l.EntryType == LedgerEntryType.RefundPaid && !l.IsVoided).Sum(l => l.Amount);

        return new AdminDashboardDto(
            pendingDoctors,
            pendingOwners,
            pendingPayments,
            received,
            commission,
            Math.Max(0m, payable - paidOut),
            Math.Max(0m, refundDue - refundPaid));
    }

    public async Task<IReadOnlyList<AdminDoctorQueueItemDto>> GetDoctorsQueueAsync(
        ApprovalStatus? status = null,
        CancellationToken cancellationToken = default)
    {
        var query = _db.DoctorProfiles.AsNoTracking();
        if (status.HasValue)
        {
            query = query.Where(d => d.ApprovalStatus == status.Value);
        }

        var profiles = await query.OrderByDescending(d => d.UpdatedAtUtc).Take(100).ToListAsync(cancellationToken);
        var allUsers = await _identityStore.SearchUsersAsync(null, cancellationToken);
        var userMap = allUsers.ToDictionary(u => u.Id);

        return profiles.Select(p =>
        {
            userMap.TryGetValue(p.UserId, out var u);
            return new AdminDoctorQueueItemDto(
                p.UserId,
                u?.FullName ?? "Doctor",
                u?.Email ?? string.Empty,
                p.Specialty,
                p.SessionPriceEgp,
                p.LicenseNumber,
                p.LicenseFileId,
                p.ApprovalStatus.ToString(),
                p.RejectionReason,
                p.UpdatedAtUtc);
        }).ToList();
    }

    public async Task ApproveDoctorAsync(Guid adminId, Guid doctorId, string? ipAddress, CancellationToken cancellationToken = default)
    {
        var profile = await _db.DoctorProfiles.FirstOrDefaultAsync(d => d.UserId == doctorId, cancellationToken)
                      ?? throw DomainException.NotFound("doctor-not-found", "Doctor profile not found.");

        var now = _clock.UtcNow;
        profile.ApprovalStatus = ApprovalStatus.Approved;
        profile.RejectionReason = null;
        profile.ApprovedByAdminId = adminId;
        profile.ApprovedAtUtc = now;
        profile.UpdatedAtUtc = now;

        _audit.Stage(adminId, "ApproveDoctor", "DoctorProfile", doctorId.ToString(), null, ipAddress);
        await _db.SaveChangesAsync(cancellationToken);

        await _notifications.SendToUserAsync(
            doctorId,
            "DoctorApproved",
            "Account Approved",
            "تم اعتماد حسابك",
            "Your medical license has been verified. You can now publish consultation slots.",
            "تمت مراجعة ترخيصك بنجاح. يمكنك الآن إضافة مواعيد الجلسات المتاحة.",
            doctorId,
            cancellationToken);
    }

    public async Task RejectDoctorAsync(Guid adminId, Guid doctorId, string reason, string? ipAddress, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(reason))
        {
            throw DomainException.BadRequest("reason-required", "Rejection reason is required.");
        }

        var profile = await _db.DoctorProfiles.FirstOrDefaultAsync(d => d.UserId == doctorId, cancellationToken)
                      ?? throw DomainException.NotFound("doctor-not-found", "Doctor profile not found.");

        var now = _clock.UtcNow;
        profile.ApprovalStatus = ApprovalStatus.Rejected;
        profile.RejectionReason = reason.Trim();
        profile.ApprovedByAdminId = adminId;
        profile.ApprovedAtUtc = null;
        profile.UpdatedAtUtc = now;

        _audit.Stage(adminId, "RejectDoctor", "DoctorProfile", doctorId.ToString(), new { reason = profile.RejectionReason }, ipAddress);
        await _db.SaveChangesAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<AdminOwnerQueueItemDto>> GetOwnersQueueAsync(
        ApprovalStatus? status = null,
        CancellationToken cancellationToken = default)
    {
        var query = _db.RestaurantOwnerProfiles.AsNoTracking();
        if (status.HasValue)
        {
            query = query.Where(o => o.ApprovalStatus == status.Value);
        }

        var profiles = await query.OrderByDescending(o => o.UpdatedAtUtc).Take(100).ToListAsync(cancellationToken);
        var allUsers = await _identityStore.SearchUsersAsync(null, cancellationToken);
        var userMap = allUsers.ToDictionary(u => u.Id);

        return profiles.Select(p =>
        {
            userMap.TryGetValue(p.UserId, out var u);
            return new AdminOwnerQueueItemDto(
                p.UserId,
                u?.FullName ?? "Owner",
                u?.Email ?? string.Empty,
                p.BusinessContactName,
                p.BusinessPhone,
                p.ApprovalStatus.ToString(),
                p.RejectionReason,
                p.UpdatedAtUtc);
        }).ToList();
    }

    public async Task ApproveOwnerAsync(Guid adminId, Guid ownerId, string? ipAddress, CancellationToken cancellationToken = default)
    {
        var profile = await _db.RestaurantOwnerProfiles.FirstOrDefaultAsync(o => o.UserId == ownerId, cancellationToken)
                      ?? throw DomainException.NotFound("owner-not-found", "Restaurant owner profile not found.");

        var now = _clock.UtcNow;
        profile.ApprovalStatus = ApprovalStatus.Approved;
        profile.RejectionReason = null;
        profile.ApprovedByAdminId = adminId;
        profile.ApprovedAtUtc = now;
        profile.UpdatedAtUtc = now;

        _audit.Stage(adminId, "ApproveRestaurantOwner", "RestaurantOwnerProfile", ownerId.ToString(), null, ipAddress);
        await _db.SaveChangesAsync(cancellationToken);
    }

    public async Task RejectOwnerAsync(Guid adminId, Guid ownerId, string reason, string? ipAddress, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(reason))
        {
            throw DomainException.BadRequest("reason-required", "Rejection reason is required.");
        }

        var profile = await _db.RestaurantOwnerProfiles.FirstOrDefaultAsync(o => o.UserId == ownerId, cancellationToken)
                      ?? throw DomainException.NotFound("owner-not-found", "Restaurant owner profile not found.");

        var now = _clock.UtcNow;
        profile.ApprovalStatus = ApprovalStatus.Rejected;
        profile.RejectionReason = reason.Trim();
        profile.ApprovedByAdminId = adminId;
        profile.ApprovedAtUtc = null;
        profile.UpdatedAtUtc = now;

        _audit.Stage(adminId, "RejectRestaurantOwner", "RestaurantOwnerProfile", ownerId.ToString(), new { reason = profile.RejectionReason }, ipAddress);
        await _db.SaveChangesAsync(cancellationToken);
    }

    public async Task<Guid> CreatePreApprovedOwnerAsync(
        Guid adminId,
        CreatePreApprovedOwnerRequest request,
        string? ipAddress,
        CancellationToken cancellationToken = default)
    {
        var now = _clock.UtcNow;
        var created = await _identityStore.CreateRestaurantOwnerUserAsync(
            request.FullName.Trim(),
            request.Email.Trim(),
            request.Password,
            "ar",
            now,
            cancellationToken);

        if (!created.Succeeded || created.User is null)
        {
            throw DomainException.BadRequest("owner-create-failed", string.Join(" ", created.Errors));
        }

        _db.RestaurantOwnerProfiles.Add(new RestaurantOwnerProfile
        {
            UserId = created.User.Id,
            BusinessContactName = request.BusinessContactName.Trim(),
            BusinessPhone = string.IsNullOrWhiteSpace(request.BusinessPhone) ? null : request.BusinessPhone.Trim(),
            ApprovalStatus = ApprovalStatus.Approved,
            ApprovedByAdminId = adminId,
            ApprovedAtUtc = now,
            UpdatedAtUtc = now
        });

        _audit.Stage(adminId, "CreatePreApprovedOwner", "RestaurantOwnerProfile", created.User.Id.ToString(), new { email = request.Email.Trim() }, ipAddress);
        await _db.SaveChangesAsync(cancellationToken);
        return created.User.Id;
    }

    public async Task<IReadOnlyList<AdminPaymentQueueItemDto>> GetPaymentsQueueAsync(
        PaymentReviewStatus? status = null,
        CancellationToken cancellationToken = default)
    {
        var query = _db.ManualPayments.AsNoTracking();
        if (status.HasValue)
        {
            query = query.Where(p => p.ReviewStatus == status.Value);
        }

        var payments = await query.OrderByDescending(p => p.SubmittedAtUtc).Take(100).ToListAsync(cancellationToken);
        if (payments.Count == 0) return [];

        var bookingIds = payments.Select(p => p.BookingId).Distinct().ToList();
        var bookings = await _db.Bookings.AsNoTracking()
            .Where(b => bookingIds.Contains(b.Id))
            .ToDictionaryAsync(b => b.Id, cancellationToken);

        var userIds = bookings.Values.SelectMany(b => new[] { b.PatientId, b.DoctorId }).Distinct();
        var users = await _identityStore.GetAllUsersByIdsAsync(userIds, cancellationToken);

        return payments.Select(p =>
        {
            bookings.TryGetValue(p.BookingId, out var b);
            return new AdminPaymentQueueItemDto(
                p.Id,
                p.BookingId,
                b?.BookingReference ?? string.Empty,
                b is not null && users.TryGetValue(b.PatientId, out var pat) ? pat.FullName : "Patient",
                b is not null && users.TryGetValue(b.DoctorId, out var doc) ? doc.FullName : "Doctor",
                p.Method.ToString(),
                p.ReferenceNumber,
                b?.GrossAmount ?? 0m,
                p.SubmittedAmount,
                p.ScreenshotFileId,
                p.ReviewStatus.ToString(),
                p.RejectionReason,
                p.SubmittedAtUtc);
        }).ToList();
    }

    public async Task ApprovePaymentAsync(Guid adminId, Guid paymentId, string? ipAddress, CancellationToken cancellationToken = default)
    {
        var payment = await _db.ManualPayments.FirstOrDefaultAsync(p => p.Id == paymentId, cancellationToken)
                      ?? throw DomainException.NotFound("payment-not-found", "Payment submission not found.");

        if (payment.ReviewStatus != PaymentReviewStatus.Pending)
        {
            throw DomainException.Conflict("payment-already-reviewed", "This payment has already been reviewed.");
        }

        var booking = await _db.Bookings.FirstOrDefaultAsync(b => b.Id == payment.BookingId, cancellationToken)
                      ?? throw DomainException.NotFound("booking-not-found", "Linked booking not found.");

        if (booking.Status != BookingStatus.AwaitingReview)
        {
            throw DomainException.Conflict("booking-not-awaiting-review", $"Booking status is '{booking.Status}'.");
        }

        var now = _clock.UtcNow;

        payment.ReviewStatus = PaymentReviewStatus.Approved;
        payment.ReviewedByAdminId = adminId;
        payment.ReviewedAtUtc = now;
        payment.RejectionReason = null;

        booking.Status = BookingStatus.Confirmed;
        booking.HoldExpiresAtUtc = null;
        booking.UpdatedAtUtc = now;

        // Write 3 append-only ledger rows atomically inside the same transaction.
        _db.LedgerEntries.AddRange(
            new LedgerEntry
            {
                Id = Guid.NewGuid(),
                BookingId = booking.Id,
                DoctorId = booking.DoctorId,
                PatientId = booking.PatientId,
                EntryType = LedgerEntryType.PaymentReceived,
                Amount = booking.GrossAmount,
                TriggeredByUserId = adminId,
                RecordedByAdminId = adminId,
                CreatedAtUtc = now
            },
            new LedgerEntry
            {
                Id = Guid.NewGuid(),
                BookingId = booking.Id,
                DoctorId = booking.DoctorId,
                PatientId = booking.PatientId,
                EntryType = LedgerEntryType.CommissionEarned,
                Amount = booking.CommissionAmount,
                TriggeredByUserId = adminId,
                RecordedByAdminId = adminId,
                CreatedAtUtc = now
            },
            new LedgerEntry
            {
                Id = Guid.NewGuid(),
                BookingId = booking.Id,
                DoctorId = booking.DoctorId,
                PatientId = booking.PatientId,
                EntryType = LedgerEntryType.DoctorPayable,
                Amount = booking.DoctorNetAmount,
                TriggeredByUserId = adminId,
                RecordedByAdminId = adminId,
                CreatedAtUtc = now
            });

        _audit.Stage(
            adminId,
            "ApprovePayment",
            "ManualPayment",
            payment.Id.ToString(),
            new { bookingId = booking.Id, reference = payment.ReferenceNumber, gross = booking.GrossAmount },
            ipAddress);

        await _db.SaveChangesAsync(cancellationToken);

        await _notifications.SendToUserAsync(
            booking.PatientId,
            "PaymentApproved",
            "Booking Confirmed",
            "تم تأكيد حجزك",
            $"Your payment for {booking.BookingReference} was verified. Your session is now confirmed.",
            $"تم تأكيد الدفع للحجز {booking.BookingReference}. جلستك مؤكدة الآن.",
            booking.Id,
            cancellationToken);
    }

    public async Task RejectPaymentAsync(Guid adminId, Guid paymentId, string reason, string? ipAddress, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(reason))
        {
            throw DomainException.BadRequest("reason-required", "Rejection reason is required.");
        }

        var payment = await _db.ManualPayments.FirstOrDefaultAsync(p => p.Id == paymentId, cancellationToken)
                      ?? throw DomainException.NotFound("payment-not-found", "Payment submission not found.");

        if (payment.ReviewStatus != PaymentReviewStatus.Pending)
        {
            throw DomainException.Conflict("payment-already-reviewed", "This payment has already been reviewed.");
        }

        var booking = await _db.Bookings.FirstOrDefaultAsync(b => b.Id == payment.BookingId, cancellationToken)
                      ?? throw DomainException.NotFound("booking-not-found", "Linked booking not found.");

        var now = _clock.UtcNow;

        payment.ReviewStatus = PaymentReviewStatus.Rejected;
        payment.ReviewedByAdminId = adminId;
        payment.ReviewedAtUtc = now;
        payment.RejectionReason = reason.Trim();

        booking.Status = BookingStatus.Rejected;
        booking.HoldExpiresAtUtc = null;
        booking.UpdatedAtUtc = now;

        _audit.Stage(
            adminId,
            "RejectPayment",
            "ManualPayment",
            payment.Id.ToString(),
            new { bookingId = booking.Id, reason = payment.RejectionReason },
            ipAddress);

        await _db.SaveChangesAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<BookingListItemDto>> GetBookingsAsync(
        BookingStatus? status = null,
        CancellationToken cancellationToken = default)
    {
        var query = _db.Bookings.AsNoTracking();
        if (status.HasValue)
        {
            query = query.Where(b => b.Status == status.Value);
        }

        var rows = await query.OrderByDescending(b => b.CreatedAtUtc).Take(100).ToListAsync(cancellationToken);
        if (rows.Count == 0) return [];

        var userIds = rows.SelectMany(r => new[] { r.DoctorId, r.PatientId }).Distinct();
        var users = await _identityStore.GetAllUsersByIdsAsync(userIds, cancellationToken);
        var doctorIds = rows.Select(r => r.DoctorId).Distinct().ToList();
        var specialties = await _db.DoctorProfiles.AsNoTracking()
            .Where(d => doctorIds.Contains(d.UserId))
            .ToDictionaryAsync(d => d.UserId, d => d.Specialty, cancellationToken);

        return rows.Select(b => new BookingListItemDto(
            b.Id,
            b.BookingReference,
            b.Status.ToString(),
            b.DoctorId,
            users.TryGetValue(b.DoctorId, out var d) ? d.FullName : "Doctor",
            specialties.TryGetValue(b.DoctorId, out var s) ? s : string.Empty,
            b.PatientId,
            users.TryGetValue(b.PatientId, out var p) ? p.FullName : "Patient",
            b.SessionStartAtUtc,
            b.SessionEndAtUtc,
            b.HoldExpiresAtUtc,
            b.GrossAmount,
            b.GoogleMeetUrl,
            b.RefundEligibility.ToString())).ToList();
    }

    public async Task CancelAndRefundBookingAsync(Guid adminId, Guid bookingId, string reason, string? ipAddress, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(reason))
        {
            throw DomainException.BadRequest("reason-required", "Reason is required.");
        }

        var booking = await _db.Bookings.FirstOrDefaultAsync(b => b.Id == bookingId, cancellationToken)
                      ?? throw DomainException.NotFound("booking-not-found", "Booking not found.");

        if (booking.Status != BookingStatus.Confirmed)
        {
            throw DomainException.Conflict("booking-not-confirmed", "Only confirmed bookings can be admin-cancelled with full refund.");
        }

        var now = _clock.UtcNow;
        booking.Status = BookingStatus.Cancelled;
        booking.CancelledByRole = UserRoles.Admin;
        booking.CancellationReason = reason.Trim();
        booking.CancelledAtUtc = now;
        booking.RefundEligibility = RefundEligibility.Full;
        booking.UpdatedAtUtc = now;

        var voidable = await _db.LedgerEntries
            .Where(l => l.BookingId == booking.Id
                        && !l.IsVoided
                        && (l.EntryType == LedgerEntryType.CommissionEarned
                            || l.EntryType == LedgerEntryType.DoctorPayable))
            .ToListAsync(cancellationToken);

        foreach (var entry in voidable)
        {
            entry.IsVoided = true;
            entry.VoidReason = $"Admin cancel-refund: {reason.Trim()}";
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
                Notes = reason.Trim(),
                TriggeredByUserId = adminId,
                RecordedByAdminId = adminId,
                CreatedAtUtc = now
            });
        }

        _audit.Stage(adminId, "AdminCancelAndRefund", "Booking", booking.Id.ToString(), new { reason = reason.Trim() }, ipAddress);
        await _db.SaveChangesAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<AdminLedgerRowDto>> GetLedgerAsync(
        LedgerEntryType? type = null,
        CancellationToken cancellationToken = default)
    {
        var query = _db.LedgerEntries.AsNoTracking();
        if (type.HasValue)
        {
            query = query.Where(l => l.EntryType == type.Value);
        }

        var rows = await query.OrderByDescending(l => l.CreatedAtUtc).Take(150).ToListAsync(cancellationToken);
        if (rows.Count == 0) return [];

        var bookingIds = rows.Select(r => r.BookingId).Distinct().ToList();
        var bookings = await _db.Bookings.AsNoTracking()
            .Where(b => bookingIds.Contains(b.Id))
            .ToDictionaryAsync(b => b.Id, cancellationToken);

        var patientIds = rows
            .Where(r => r.PatientId.HasValue)
            .Select(r => r.PatientId!.Value)
            .Distinct()
            .ToList();
        var patients = patientIds.Count > 0
            ? await _identityStore.GetAllUsersByIdsAsync(patientIds, cancellationToken)
            : new Dictionary<Guid, PublicUserBasicInfo>();

        var payments = await _db.ManualPayments.AsNoTracking()
            .Where(p => bookingIds.Contains(p.BookingId))
            .ToDictionaryAsync(p => p.BookingId, cancellationToken);

        var settledEntries = await _db.LedgerEntries.AsNoTracking()
            .Where(l => bookingIds.Contains(l.BookingId)
                        && !l.IsVoided
                        && (l.EntryType == LedgerEntryType.RefundPaid
                            || l.EntryType == LedgerEntryType.DoctorPayoutPaid))
            .Select(l => new { l.BookingId, l.EntryType })
            .ToListAsync(cancellationToken);

        var refundPaidBookings = settledEntries
            .Where(x => x.EntryType == LedgerEntryType.RefundPaid)
            .Select(x => x.BookingId)
            .ToHashSet();

        var payoutPaidBookings = settledEntries
            .Where(x => x.EntryType == LedgerEntryType.DoctorPayoutPaid)
            .Select(x => x.BookingId)
            .ToHashSet();

        return rows.Select(l =>
        {
            bookings.TryGetValue(l.BookingId, out var b);
            PublicUserBasicInfo? pat = null;
            if (l.PatientId.HasValue)
            {
                patients.TryGetValue(l.PatientId.Value, out pat);
            }
            payments.TryGetValue(l.BookingId, out var pay);
            var isSettled = l.EntryType switch
            {
                LedgerEntryType.RefundDue => refundPaidBookings.Contains(l.BookingId),
                LedgerEntryType.DoctorPayable => payoutPaidBookings.Contains(l.BookingId),
                LedgerEntryType.RefundPaid or LedgerEntryType.DoctorPayoutPaid => true,
                _ => false,
            };

            return new AdminLedgerRowDto(
                l.Id,
                l.BookingId,
                b?.BookingReference ?? string.Empty,
                b?.Status.ToString() ?? string.Empty,
                b?.RefundEligibility.ToString() ?? string.Empty,
                l.EntryType.ToString(),
                l.Amount,
                l.IsVoided,
                l.VoidReason,
                l.ExternalTransferReference,
                l.CreatedAtUtc,
                pat?.FullName,
                null,
                pay?.Method.ToString(),
                pay?.ReferenceNumber,
                isSettled);
        }).ToList();
    }

    public async Task MarkDoctorPayoutPaidAsync(
        Guid adminId,
        Guid bookingId,
        MarkTransferPaidRequest request,
        string? ipAddress,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(request.ExternalTransferReference))
        {
            throw DomainException.BadRequest("reference-required", "External transfer reference is required.");
        }

        var booking = await _db.Bookings.AsNoTracking()
            .FirstOrDefaultAsync(b => b.Id == bookingId, cancellationToken)
            ?? throw DomainException.NotFound("booking-not-found", "Booking not found.");

        // Payout eligibility guard: booking must be Completed OR Cancelled with No Refund.
        var eligible = booking.Status == BookingStatus.Completed
                       || (booking.Status == BookingStatus.Cancelled && booking.RefundEligibility == RefundEligibility.None);

        if (!eligible)
        {
            throw DomainException.Conflict(
                "payout-not-eligible",
                "Doctor payout can only be marked paid after the session is completed (or cancelled with no refund).");
        }

        var payable = await _db.LedgerEntries.AsNoTracking()
            .FirstOrDefaultAsync(l => l.BookingId == bookingId && l.EntryType == LedgerEntryType.DoctorPayable && !l.IsVoided, cancellationToken)
            ?? throw DomainException.Conflict("no-active-payable", "No active doctor payable exists for this booking.");

        var alreadyPaid = await _db.LedgerEntries.AsNoTracking()
            .AnyAsync(l => l.BookingId == bookingId && l.EntryType == LedgerEntryType.DoctorPayoutPaid, cancellationToken);

        if (alreadyPaid)
        {
            throw DomainException.Conflict("payout-already-paid", "Doctor payout for this booking has already been marked paid.");
        }

        var now = _clock.UtcNow;
        _db.LedgerEntries.Add(new LedgerEntry
        {
            Id = Guid.NewGuid(),
            BookingId = bookingId,
            DoctorId = booking.DoctorId,
            PatientId = booking.PatientId,
            EntryType = LedgerEntryType.DoctorPayoutPaid,
            Amount = payable.Amount,
            ExternalTransferReference = request.ExternalTransferReference.Trim(),
            Notes = request.Notes?.Trim(),
            TriggeredByUserId = adminId,
            RecordedByAdminId = adminId,
            CreatedAtUtc = now
        });

        _audit.Stage(
            adminId,
            "MarkPayoutPaid",
            "Booking",
            bookingId.ToString(),
            new { amount = payable.Amount, reference = request.ExternalTransferReference.Trim() },
            ipAddress);

        await _db.SaveChangesAsync(cancellationToken);
    }

    public async Task MarkRefundPaidAsync(
        Guid adminId,
        Guid bookingId,
        MarkTransferPaidRequest request,
        string? ipAddress,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(request.ExternalTransferReference))
        {
            throw DomainException.BadRequest("reference-required", "External transfer reference is required.");
        }

        var refundDue = await _db.LedgerEntries.AsNoTracking()
            .FirstOrDefaultAsync(l => l.BookingId == bookingId && l.EntryType == LedgerEntryType.RefundDue && !l.IsVoided, cancellationToken)
            ?? throw DomainException.Conflict("no-refund-due", "No pending refund exists for this booking.");

        var alreadyPaid = await _db.LedgerEntries.AsNoTracking()
            .AnyAsync(l => l.BookingId == bookingId && l.EntryType == LedgerEntryType.RefundPaid, cancellationToken);

        if (alreadyPaid)
        {
            throw DomainException.Conflict("refund-already-paid", "Refund for this booking has already been marked paid.");
        }

        var now = _clock.UtcNow;
        _db.LedgerEntries.Add(new LedgerEntry
        {
            Id = Guid.NewGuid(),
            BookingId = bookingId,
            DoctorId = refundDue.DoctorId,
            PatientId = refundDue.PatientId,
            EntryType = LedgerEntryType.RefundPaid,
            Amount = refundDue.Amount,
            ExternalTransferReference = request.ExternalTransferReference.Trim(),
            Notes = request.Notes?.Trim(),
            TriggeredByUserId = adminId,
            RecordedByAdminId = adminId,
            CreatedAtUtc = now
        });

        if (refundDue.PatientId.HasValue)
        {
            _db.NotificationLogs.Add(new NotificationLog
            {
                Id = Guid.NewGuid(),
                UserId = refundDue.PatientId.Value,
                Type = "RefundPaid",
                TitleEn = "Refund Transferred",
                TitleAr = "تم تحويل الاسترداد",
                BodyEn = $"Your refund of {refundDue.Amount:N2} EGP has been transferred (Ref: {request.ExternalTransferReference.Trim()}).",
                BodyAr = $"تم تحويل مبلغ الاسترداد ({refundDue.Amount:N2} ج.م) إليك بنجاح (مرجع: {request.ExternalTransferReference.Trim()}).",
                ReferenceId = bookingId,
                IsRead = false,
                CreatedAtUtc = now
            });
        }

        _audit.Stage(
            adminId,
            "MarkRefundPaid",
            "Booking",
            bookingId.ToString(),
            new { amount = refundDue.Amount, reference = request.ExternalTransferReference.Trim() },
            ipAddress);

        await _db.SaveChangesAsync(cancellationToken);
    }

    public Task<IReadOnlyList<IdentityUserRecord>> GetUsersAsync(string? search = null, CancellationToken cancellationToken = default) =>
        _identityStore.SearchUsersAsync(search, cancellationToken);

    public async Task SuspendUserAsync(Guid adminId, Guid userId, string? ipAddress, CancellationToken cancellationToken = default)
    {
        if (adminId == userId)
        {
            throw DomainException.Forbidden("cannot-suspend-self", "You cannot suspend your own administrator account.");
        }

        await _identityStore.SetUserActiveStatusAsync(userId, false, cancellationToken);

        var now = _clock.UtcNow;
        var activeTokens = await _db.RefreshTokens
            .Where(t => t.UserId == userId && t.RevokedAtUtc == null)
            .ToListAsync(cancellationToken);

        foreach (var token in activeTokens)
        {
            token.RevokedAtUtc = now;
        }

        _audit.Stage(adminId, "SuspendUser", "User", userId.ToString(), null, ipAddress);
        await _db.SaveChangesAsync(cancellationToken);
    }

    public async Task ReactivateUserAsync(Guid adminId, Guid userId, string? ipAddress, CancellationToken cancellationToken = default)
    {
        await _identityStore.SetUserActiveStatusAsync(userId, true, cancellationToken);
        _audit.Stage(adminId, "ReactivateUser", "User", userId.ToString(), null, ipAddress);
        await _db.SaveChangesAsync(cancellationToken);
    }

    public async Task<decimal> GetDefaultCommissionRateAsync(CancellationToken cancellationToken = default)
    {
        var setting = await _db.SystemSettings.AsNoTracking()
            .FirstOrDefaultAsync(s => s.Key == DefaultCommissionRateKey, cancellationToken);

        return setting is not null && decimal.TryParse(setting.Value, NumberStyles.Number, CultureInfo.InvariantCulture, out var parsed)
            ? parsed
            : 0.1500m;
    }

    public async Task UpdateDefaultCommissionRateAsync(Guid adminId, decimal newRate, string? ipAddress, CancellationToken cancellationToken = default)
    {
        if (newRate < 0m || newRate > 1m)
        {
            throw DomainException.BadRequest("invalid-commission-rate", "Commission rate must be between 0.0000 and 1.0000.");
        }

        var now = _clock.UtcNow;
        var formatted = newRate.ToString("0.0000", CultureInfo.InvariantCulture);

        var setting = await _db.SystemSettings.FirstOrDefaultAsync(s => s.Key == DefaultCommissionRateKey, cancellationToken);
        if (setting is null)
        {
            _db.SystemSettings.Add(new SystemSetting
            {
                Key = DefaultCommissionRateKey,
                Value = formatted,
                UpdatedByAdminId = adminId,
                UpdatedAtUtc = now
            });
        }
        else
        {
            setting.Value = formatted;
            setting.UpdatedByAdminId = adminId;
            setting.UpdatedAtUtc = now;
        }

        _audit.Stage(adminId, "UpdateCommissionRate", "SystemSetting", DefaultCommissionRateKey, new { newRate = formatted }, ipAddress);
        await _db.SaveChangesAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<AdminAuditLogDto>> GetAuditLogsAsync(int take = 100, CancellationToken cancellationToken = default)
    {
        var safeTake = Math.Clamp(take, 1, 200);
        var logs = await _db.AdminAuditLogs.AsNoTracking()
            .OrderByDescending(a => a.CreatedAtUtc)
            .Take(safeTake)
            .ToListAsync(cancellationToken);

        var adminIds = logs.Select(l => l.AdminUserId).Distinct();
        var admins = await _identityStore.GetAllUsersByIdsAsync(adminIds, cancellationToken);

        return logs.Select(l => new AdminAuditLogDto(
            l.Id,
            l.AdminUserId,
            admins.TryGetValue(l.AdminUserId, out var a) ? a.FullName : "Admin",
            l.Action,
            l.TargetEntityType,
            l.TargetEntityId,
            l.DetailsJson,
            l.IpAddress,
            l.CreatedAtUtc)).ToList();
    }
}
