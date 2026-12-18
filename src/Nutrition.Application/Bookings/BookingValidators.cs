using FluentValidation;

namespace Nutrition.Application.Bookings;

public sealed class HoldSlotRequestValidator : AbstractValidator<HoldSlotRequest>
{
    public HoldSlotRequestValidator()
    {
        RuleFor(x => x.SlotId).NotEmpty();
    }
}

public sealed class CancelBookingRequestValidator : AbstractValidator<CancelBookingRequest>
{
    public CancelBookingRequestValidator()
    {
        RuleFor(x => x.Reason)
            .NotEmpty().WithMessage("Cancellation reason is required.")
            .MinimumLength(3).MaximumLength(500);
    }
}

public sealed class SetMeetLinkRequestValidator : AbstractValidator<SetMeetLinkRequest>
{
    public SetMeetLinkRequestValidator()
    {
        RuleFor(x => x.GoogleMeetUrl)
            .NotEmpty()
            .MaximumLength(500)
            .Must(BeValidGoogleMeetUrl)
            .WithMessage("Google Meet link must be a valid HTTPS URL on meet.google.com.");
    }

    private static bool BeValidGoogleMeetUrl(string? url)
    {
        if (string.IsNullOrWhiteSpace(url)) return false;
        if (!Uri.TryCreate(url.Trim(), UriKind.Absolute, out var uri)) return false;
        return uri.Scheme == Uri.UriSchemeHttps
               && string.Equals(uri.Host, "meet.google.com", StringComparison.OrdinalIgnoreCase)
               && uri.AbsolutePath.Length > 1;
    }
}

public sealed class SubmitReviewRequestValidator : AbstractValidator<SubmitReviewRequest>
{
    public SubmitReviewRequestValidator()
    {
        RuleFor(x => x.Rating).InclusiveBetween(1, 5);
        RuleFor(x => x.Comment).MaximumLength(1000).When(x => !string.IsNullOrWhiteSpace(x.Comment));
    }
}

public sealed class SubmitManualPaymentRequestValidator : AbstractValidator<SubmitManualPaymentRequest>
{
    public SubmitManualPaymentRequestValidator()
    {
        RuleFor(x => x.Method)
            .NotEmpty()
            .Must(m => m.Equals("InstaPay", StringComparison.OrdinalIgnoreCase)
                       || m.Equals("VodafoneCash", StringComparison.OrdinalIgnoreCase))
            .WithMessage("Payment method must be InstaPay or VodafoneCash.");

        RuleFor(x => x.ReferenceNumber)
            .NotEmpty().WithMessage("Sender phone or account number is required.")
            .MinimumLength(4).MaximumLength(100);

        RuleFor(x => x.SubmittedAmount)
            .GreaterThan(0).WithMessage("Submitted amount must be greater than zero.");
    }
}
