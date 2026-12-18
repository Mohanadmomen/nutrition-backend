namespace Nutrition.Application.Bookings;

public sealed record HoldSlotRequest(Guid SlotId);

public sealed record CancelBookingRequest(string Reason);

public sealed record SetMeetLinkRequest(string GoogleMeetUrl);

public sealed record SubmitReviewRequest(int Rating, string? Comment);

public sealed record SubmitManualPaymentRequest(
    string Method,
    string ReferenceNumber,
    decimal SubmittedAmount);

public sealed record ManualPaymentSummaryDto(
    Guid Id,
    string Method,
    string ReferenceNumber,
    decimal SubmittedAmount,
    string ReviewStatus,
    string? RejectionReason,
    DateTime SubmittedAtUtc,
    string? ScreenshotUrl = null);

public sealed record BookingListItemDto(
    Guid Id,
    string BookingReference,
    string Status,
    Guid DoctorId,
    string DoctorName,
    string DoctorSpecialty,
    Guid PatientId,
    string PatientName,
    DateTime SessionStartAtUtc,
    DateTime SessionEndAtUtc,
    DateTime? HoldExpiresAtUtc,
    decimal GrossAmountEgp,
    string? GoogleMeetUrl,
    string RefundEligibility);

public sealed record BookingDetailDto(
    Guid Id,
    string BookingReference,
    string Status,
    Guid DoctorId,
    string DoctorName,
    string DoctorSpecialty,
    Guid PatientId,
    string PatientName,
    DateTime SessionStartAtUtc,
    DateTime SessionEndAtUtc,
    DateTime? HoldExpiresAtUtc,
    decimal GrossAmountEgp,
    string? GoogleMeetUrl,
    string RefundEligibility,
    string? CancellationReason,
    ManualPaymentSummaryDto? ManualPayment,
    bool CanCancelWithFullRefund,
    bool CanReview,
    string RefundStatus = "None",
    decimal? RefundAmountEgp = null,
    string? RefundReference = null,
    DateTime? RefundPaidAtUtc = null);

public sealed record DoctorReviewDto(
    Guid Id,
    Guid BookingId,
    string PatientFirstName,
    int Rating,
    string? Comment,
    DateTime CreatedAtUtc);

public sealed record PaymentInstructionsDto(
    string InstaPayHandle,
    string VodafoneCashNumber,
    string AccountHolderName,
    int HoldDurationMinutes,
    string InstructionsAr,
    string InstructionsEn);

public sealed record DoctorLedgerItemDto(
    Guid Id,
    Guid BookingId,
    string EntryType,
    decimal Amount,
    bool IsVoided,
    string? VoidReason,
    string? ExternalTransferReference,
    DateTime CreatedAtUtc);

public sealed record DoctorEarningsSummaryDto(
    decimal TotalGrossEgp,
    decimal TotalCommissionEgp,
    decimal NetOwedEgp,
    decimal TotalPaidOutEgp,
    IReadOnlyList<DoctorLedgerItemDto> Items);

public sealed record BookingDietPlanDto(
    Guid Id,
    Guid BookingId,
    string Title,
    int DailyCalorieTarget,
    int ProteinTargetG,
    int WaterTargetMl,
    string? Notes,
    string? PdfUrl,
    DateTime UpdatedAtUtc);

public sealed record UpsertDietPlanRequest(
    string Title,
    int DailyCalorieTarget,
    int ProteinTargetG,
    int WaterTargetMl,
    string? Notes);

public sealed record PatientIntakeSummaryDto(
    string PatientName,
    decimal? HeightCm,
    decimal? CurrentWeightKg,
    decimal? TargetWeightKg,
    int DailyCalorieTarget,
    string? GoalSummary,
    string? Allergies,
    string? MedicalNotes);

public sealed record BookingMessageDto(
    Guid Id,
    Guid BookingId,
    Guid SenderUserId,
    string SenderRole,
    string SenderName,
    string Body,
    DateTime CreatedAtUtc);

public sealed record BookingMessagesResponseDto(
    bool CanSend,
    int DaysRemaining,
    IReadOnlyList<BookingMessageDto> Messages);

public sealed record PatientChatSummaryDto(
    Guid BookingId,
    string BookingReference,
    Guid DoctorId,
    string DoctorName,
    string DoctorSpecialty,
    string? DoctorAvatarUrl,
    string BookingStatus,
    bool CanSend,
    int DaysRemaining,
    string? LastMessageBody,
    DateTime? LastMessageAtUtc,
    int MessageCount);

public sealed record PatientPaymentTrackItemDto(
    Guid BookingId,
    string BookingReference,
    string DoctorName,
    string DoctorSpecialty,
    DateTime SessionStartAtUtc,
    string BookingStatus,
    DateTime? HoldExpiresAtUtc,
    decimal GrossAmountEgp,
    string? Method,
    string? SenderNumber,
    decimal? SubmittedAmount,
    string? ReviewStatus,
    string? RejectionReason,
    DateTime? SubmittedAtUtc,
    string? ScreenshotUrl,
    string RefundStatus,
    decimal? RefundAmountEgp,
    string? RefundReference,
    DateTime? RefundPaidAtUtc);

public sealed record SendBookingMessageRequest(string Body);
