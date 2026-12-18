namespace Nutrition.Application.Admin;

public sealed record AdminDashboardDto(
    int PendingDoctorsCount,
    int PendingOwnersCount,
    int PendingPaymentsCount,
    decimal TotalPaymentsReceivedEgp,
    decimal TotalCommissionEarnedEgp,
    decimal PendingDoctorPayoutsEgp,
    decimal PendingPatientRefundsEgp);

public sealed record AdminDoctorQueueItemDto(
    Guid DoctorId,
    string FullName,
    string Email,
    string Specialty,
    decimal SessionPriceEgp,
    string LicenseNumber,
    Guid LicenseFileId,
    string ApprovalStatus,
    string? RejectionReason,
    DateTime UpdatedAtUtc);

public sealed record AdminOwnerQueueItemDto(
    Guid OwnerId,
    string FullName,
    string Email,
    string BusinessContactName,
    string? BusinessPhone,
    string ApprovalStatus,
    string? RejectionReason,
    DateTime UpdatedAtUtc);

public sealed record CreatePreApprovedOwnerRequest(
    string FullName,
    string Email,
    string Password,
    string BusinessContactName,
    string? BusinessPhone);

public sealed record RejectWithReasonRequest(string Reason);

public sealed record AdminPaymentQueueItemDto(
    Guid PaymentId,
    Guid BookingId,
    string BookingReference,
    string PatientName,
    string DoctorName,
    string Method,
    string ReferenceNumber,
    decimal ExpectedGrossAmountEgp,
    decimal SubmittedAmountEgp,
    Guid ScreenshotFileId,
    string ReviewStatus,
    string? RejectionReason,
    DateTime SubmittedAtUtc);

public sealed record MarkTransferPaidRequest(string ExternalTransferReference, string? Notes);

public sealed record AdminLedgerRowDto(
    Guid Id,
    Guid BookingId,
    string BookingReference,
    string BookingStatus,
    string RefundEligibility,
    string EntryType,
    decimal Amount,
    bool IsVoided,
    string? VoidReason,
    string? ExternalTransferReference,
    DateTime CreatedAtUtc,
    string? PatientName = null,
    string? PatientPhone = null,
    string? PaymentMethod = null,
    string? SenderPaymentNumber = null,
    bool IsSettled = false);

public sealed record UpdateCommissionRateRequest(decimal DefaultCommissionRate);

public sealed record AdminAuditLogDto(
    Guid Id,
    Guid AdminUserId,
    string AdminName,
    string Action,
    string TargetEntityType,
    string TargetEntityId,
    string? DetailsJson,
    string? IpAddress,
    DateTime CreatedAtUtc);
