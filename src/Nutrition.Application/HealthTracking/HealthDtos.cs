namespace Nutrition.Application.HealthTracking;

public sealed record LogWeightRequest(decimal WeightKg, DateTime? LoggedAtUtc, string? Note);

public sealed record WeightLogDto(Guid Id, decimal WeightKg, DateTime LoggedAtUtc, string? Note);

public sealed record UpdateWaterGoalRequest(
    int DailyTargetMl,
    bool ReminderEnabled,
    int ReminderIntervalMinutes,
    string QuietHoursStartLocal,
    string QuietHoursEndLocal);

public sealed record WaterGoalDto(
    int DailyTargetMl,
    bool ReminderEnabled,
    int ReminderIntervalMinutes,
    string QuietHoursStartLocal,
    string QuietHoursEndLocal);

public sealed record LogWaterRequest(int AmountMl, DateTime? LoggedAtUtc);

public sealed record WaterLogDto(Guid Id, int AmountMl, DateTime LoggedAtUtc);

public sealed record LogMealRequest(
    string MealType,
    string Description,
    int? EstimatedCalories,
    DateTime? LoggedAtUtc,
    int? ProteinG = null,
    int? CarbsG = null,
    int? FatG = null);

public sealed record MealLogDto(
    Guid Id,
    string MealType,
    string Description,
    int? EstimatedCalories,
    DateTime LoggedAtUtc,
    int? ProteinG = null,
    int? CarbsG = null,
    int? FatG = null);

public sealed record PatientHealthProfileDto(
    decimal? HeightCm,
    decimal? StartingWeightKg,
    decimal? TargetWeightKg,
    int DailyCalorieTarget,
    int ProteinTargetG,
    int CarbsTargetG,
    int FatTargetG,
    string? GoalSummary,
    string? Allergies,
    string? MedicalNotes);

public sealed record UpdatePatientHealthProfileRequest(
    decimal? HeightCm,
    decimal? StartingWeightKg,
    decimal? TargetWeightKg,
    int DailyCalorieTarget,
    int ProteinTargetG,
    int CarbsTargetG,
    int FatTargetG,
    string? GoalSummary,
    string? Allergies,
    string? MedicalNotes);

public sealed record HealthSummaryDto(
    decimal? LatestWeightKg,
    DateTime? LatestWeightAtUtc,
    int TodayWaterMl,
    int DailyWaterTargetMl,
    int TodayMealCount,
    int TodayEstimatedCalories,
    decimal? StartingWeightKg = null,
    decimal? TargetWeightKg = null,
    int DailyCalorieTarget = 1950,
    int TodayProteinG = 0,
    int ProteinTargetG = 140,
    int TodayCarbsG = 0,
    int CarbsTargetG = 200,
    int TodayFatG = 0,
    int FatTargetG = 60);
