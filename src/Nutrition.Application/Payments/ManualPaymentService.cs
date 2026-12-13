using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Nutrition.Application.Bookings;
using Nutrition.Application.Common.Interfaces;
using Nutrition.Application.Files;
using Nutrition.Domain.Entities;
using Nutrition.Domain.Enums;
using Nutrition.Domain.Exceptions;
using Nutrition.Domain.Services;

namespace Nutrition.Application.Payments;

public interface IManualPaymentService
{
    Task<ManualPaymentSummaryDto> SubmitPaymentProofAsync(
        Guid patientId,
        Guid bookingId,
        SubmitManualPaymentRequest request,
        Stream screenshotStream,
        string screenshotFileName,
        CancellationToken cancellationToken = default);
}

public sealed class ManualPaymentService : IManualPaymentService
{
    private readonly IAppDbContext _db;
    private readonly IFileService _fileService;
    private readonly IClock _clock;
    private readonly IValidator<SubmitManualPaymentRequest> _validator;

    public ManualPaymentService(
        IAppDbContext db,
        IFileService fileService,
        IClock clock,
        IValidator<SubmitManualPaymentRequest> validator)
    {
        _db = db;
        _fileService = fileService;
        _clock = clock;
        _validator = validator;
    }

    public async Task<ManualPaymentSummaryDto> SubmitPaymentProofAsync(
        Guid patientId,
        Guid bookingId,
        SubmitManualPaymentRequest request,
        Stream screenshotStream,
        string screenshotFileName,
        CancellationToken cancellationToken = default)
    {
        var validation = await _validator.ValidateAsync(request, cancellationToken);
        if (!validation.IsValid)
        {
            var errors = validation.Errors
                .GroupBy(e => e.PropertyName)
                .ToDictionary(g => g.Key, g => g.Select(e => e.ErrorMessage).ToArray());
            throw DomainException.BadRequest("validation-error", "One or more validation errors occurred.", errors);
        }

        var normalizedRef = PaymentReferenceNormalizer.Normalize(request.ReferenceNumber);
        if (normalizedRef.Length < 4)
        {
            throw DomainException.BadRequest("invalid-reference", "Transaction reference number is too short.");
        }

        var now = _clock.UtcNow;

        var booking = await _db.Bookings
            .FirstOrDefaultAsync(b => b.Id == bookingId && b.PatientId == patientId, cancellationToken)
            ?? throw DomainException.NotFound("booking-not-found", "Booking was not found.");

        if (booking.Status != BookingStatus.Held)
        {
            throw DomainException.Conflict(
                "booking-not-held",
                $"Cannot submit payment for a booking in status '{booking.Status}'.");
        }

        if (booking.HoldExpiresAtUtc.HasValue && booking.HoldExpiresAtUtc.Value <= now)
        {
            booking.Status = BookingStatus.Expired;
            booking.HoldExpiresAtUtc = null;
            booking.UpdatedAtUtc = now;
            await _db.SaveChangesAsync(cancellationToken);

            throw DomainException.Conflict(
                "hold-expired",
                "Your 30-minute hold has expired. Please select an available slot again.");
        }

        // Fast-path duplicate reference check (SQL Server UX_ManualPayments_ReferenceNumber is the atomic referee).
        var referenceInUse = await _db.ManualPayments
            .AsNoTracking()
            .AnyAsync(p => p.ReferenceNumber == normalizedRef
                           && (p.ReviewStatus == PaymentReviewStatus.Pending
                               || p.ReviewStatus == PaymentReviewStatus.Approved),
                cancellationToken);

        if (referenceInUse)
        {
            throw DomainException.Conflict(
                "duplicate-payment-reference",
                "This transaction reference number has already been used.");
        }

        var screenshot = await _fileService.UploadPrivateFileAsync(
            patientId,
            FileCategory.PaymentScreenshot,
            screenshotStream,
            screenshotFileName,
            cancellationToken);

        var method = Enum.Parse<PaymentMethod>(request.Method, ignoreCase: true);

        var payment = new ManualPayment
        {
            Id = Guid.NewGuid(),
            BookingId = booking.Id,
            Method = method,
            ReferenceNumber = normalizedRef,
            ScreenshotFileId = screenshot.Id,
            SubmittedAmount = Math.Round(request.SubmittedAmount, 2, MidpointRounding.AwayFromZero),
            SubmittedAtUtc = now,
            ReviewStatus = PaymentReviewStatus.Pending
        };

        // Transition Held -> AwaitingReview and clear HoldExpiresAtUtc so HoldExpirationWorker
        // will NEVER auto-expire a booking with an uploaded payment proof.
        booking.Status = BookingStatus.AwaitingReview;
        booking.HoldExpiresAtUtc = null;
        booking.UpdatedAtUtc = now;

        _db.ManualPayments.Add(payment);

        try
        {
            await _db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (BookingService.IsUniqueConstraintViolation(ex))
        {
            throw DomainException.Conflict(
                "duplicate-payment-reference",
                "This transaction reference number has already been submitted.");
        }

        return new ManualPaymentSummaryDto(
            payment.Id,
            payment.Method.ToString(),
            payment.ReferenceNumber,
            payment.SubmittedAmount,
            payment.ReviewStatus.ToString(),
            payment.RejectionReason,
            payment.SubmittedAtUtc);
    }
}
