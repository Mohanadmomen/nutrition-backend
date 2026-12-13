using FluentValidation;

namespace Nutrition.Application.Doctors;

public sealed class RegisterDoctorRequestValidator : AbstractValidator<RegisterDoctorRequest>
{
    public RegisterDoctorRequestValidator()
    {
        RuleFor(x => x.FullName)
            .NotEmpty().MinimumLength(2).MaximumLength(150);

        RuleFor(x => x.Email)
            .NotEmpty().EmailAddress().MaximumLength(256);

        RuleFor(x => x.Password)
            .NotEmpty().MinimumLength(8).MaximumLength(128)
            .Matches("[A-Z]").WithMessage("Password must contain at least one uppercase letter.")
            .Matches("[a-z]").WithMessage("Password must contain at least one lowercase letter.")
            .Matches("[0-9]").WithMessage("Password must contain at least one digit.");

        RuleFor(x => x.Specialty)
            .NotEmpty().MinimumLength(2).MaximumLength(120);

        RuleFor(x => x.SessionPriceEgp)
            .GreaterThan(0).WithMessage("Session price must be greater than 0 EGP.")
            .LessThanOrEqualTo(50000);

        RuleFor(x => x.SessionDurationMinutes)
            .InclusiveBetween(15, 180);

        RuleFor(x => x.LicenseNumber)
            .NotEmpty().MinimumLength(3).MaximumLength(100);

        RuleFor(x => x.Bio)
            .MaximumLength(2000)
            .When(x => !string.IsNullOrWhiteSpace(x.Bio));

        RuleFor(x => x.PreferredLocale)
            .Must(locale => string.IsNullOrWhiteSpace(locale) || locale is "ar" or "en")
            .WithMessage("Preferred locale must be 'ar' or 'en'.");
    }
}

public sealed class UpdateDoctorProfileRequestValidator : AbstractValidator<UpdateDoctorProfileRequest>
{
    public UpdateDoctorProfileRequestValidator()
    {
        RuleFor(x => x.Specialty)
            .NotEmpty().MinimumLength(2).MaximumLength(120);

        RuleFor(x => x.Bio)
            .MaximumLength(2000)
            .When(x => !string.IsNullOrWhiteSpace(x.Bio));

        RuleFor(x => x.SessionPriceEgp)
            .GreaterThan(0).LessThanOrEqualTo(50000);

        RuleFor(x => x.SessionDurationMinutes)
            .InclusiveBetween(15, 180);
    }
}

public sealed class CreateSlotRequestValidator : AbstractValidator<CreateSlotRequest>
{
    public CreateSlotRequestValidator()
    {
        RuleFor(x => x.EndAtUtc)
            .GreaterThan(x => x.StartAtUtc)
            .WithMessage("Slot end time must be after start time.");

        RuleFor(x => x)
            .Must(x => (x.EndAtUtc - x.StartAtUtc).TotalMinutes is >= 15 and <= 180)
            .WithMessage("Slot duration must be between 15 and 180 minutes.");
    }
}

public sealed class CreateBulkSlotsRequestValidator : AbstractValidator<CreateBulkSlotsRequest>
{
    public CreateBulkSlotsRequestValidator()
    {
        RuleFor(x => x.EndDateUtc)
            .GreaterThanOrEqualTo(x => x.StartDateUtc)
            .Must((req, end) => end.DayNumber - req.StartDateUtc.DayNumber <= 60)
            .WithMessage("Bulk slot range cannot exceed 60 days.");

        RuleFor(x => x.DaysOfWeek)
            .NotEmpty()
            .Must(days => days.All(d => d is >= 0 and <= 6))
            .WithMessage("DaysOfWeek values must be between 0 (Sunday) and 6 (Saturday).");

        RuleFor(x => x.DurationMinutes).InclusiveBetween(15, 180);
        RuleFor(x => x.SlotsPerDay).InclusiveBetween(1, 20);
        RuleFor(x => x.GapMinutes).InclusiveBetween(0, 120);
    }
}
