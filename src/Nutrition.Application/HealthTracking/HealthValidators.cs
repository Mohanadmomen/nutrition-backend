using FluentValidation;

namespace Nutrition.Application.HealthTracking;

public sealed class LogWeightRequestValidator : AbstractValidator<LogWeightRequest>
{
    public LogWeightRequestValidator()
    {
        RuleFor(x => x.WeightKg).InclusiveBetween(20m, 350m);
        RuleFor(x => x.Note).MaximumLength(300).When(x => !string.IsNullOrWhiteSpace(x.Note));
    }
}

public sealed class UpdateWaterGoalRequestValidator : AbstractValidator<UpdateWaterGoalRequest>
{
    public UpdateWaterGoalRequestValidator()
    {
        RuleFor(x => x.DailyTargetMl).InclusiveBetween(500, 8000);
        RuleFor(x => x.ReminderIntervalMinutes).InclusiveBetween(30, 360);
        RuleFor(x => x.QuietHoursStartLocal).Must(t => TimeOnly.TryParse(t, out _)).WithMessage("Invalid quiet hours start time.");
        RuleFor(x => x.QuietHoursEndLocal).Must(t => TimeOnly.TryParse(t, out _)).WithMessage("Invalid quiet hours end time.");
    }
}

public sealed class LogWaterRequestValidator : AbstractValidator<LogWaterRequest>
{
    public LogWaterRequestValidator()
    {
        RuleFor(x => x.AmountMl).InclusiveBetween(50, 2000);
    }
}

public sealed class LogMealRequestValidator : AbstractValidator<LogMealRequest>
{
    public LogMealRequestValidator()
    {
        RuleFor(x => x.MealType)
            .NotEmpty()
            .Must(m => m is "Breakfast" or "Lunch" or "Dinner" or "Snack")
            .WithMessage("MealType must be Breakfast, Lunch, Dinner, or Snack.");
        RuleFor(x => x.Description).NotEmpty().MinimumLength(2).MaximumLength(500);
        RuleFor(x => x.EstimatedCalories).InclusiveBetween(1, 5000).When(x => x.EstimatedCalories.HasValue);
    }
}
