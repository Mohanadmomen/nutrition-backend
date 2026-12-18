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
        RuleFor(x => x.ProteinG).InclusiveBetween(0, 500).When(x => x.ProteinG.HasValue);
        RuleFor(x => x.CarbsG).InclusiveBetween(0, 800).When(x => x.CarbsG.HasValue);
        RuleFor(x => x.FatG).InclusiveBetween(0, 400).When(x => x.FatG.HasValue);
    }
}

public sealed class UpdatePatientHealthProfileRequestValidator : AbstractValidator<UpdatePatientHealthProfileRequest>
{
    public UpdatePatientHealthProfileRequestValidator()
    {
        RuleFor(x => x.HeightCm).InclusiveBetween(80m, 250m).When(x => x.HeightCm.HasValue);
        RuleFor(x => x.StartingWeightKg).InclusiveBetween(20m, 350m).When(x => x.StartingWeightKg.HasValue);
        RuleFor(x => x.TargetWeightKg).InclusiveBetween(20m, 350m).When(x => x.TargetWeightKg.HasValue);
        RuleFor(x => x.DailyCalorieTarget).InclusiveBetween(800, 6000);
        RuleFor(x => x.ProteinTargetG).InclusiveBetween(20, 400);
        RuleFor(x => x.CarbsTargetG).InclusiveBetween(20, 700);
        RuleFor(x => x.FatTargetG).InclusiveBetween(15, 250);
        RuleFor(x => x.GoalSummary).MaximumLength(200).When(x => !string.IsNullOrWhiteSpace(x.GoalSummary));
        RuleFor(x => x.Allergies).MaximumLength(500).When(x => !string.IsNullOrWhiteSpace(x.Allergies));
        RuleFor(x => x.MedicalNotes).MaximumLength(1000).When(x => !string.IsNullOrWhiteSpace(x.MedicalNotes));
    }
}
