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

public sealed record LogMealRequest(string MealType, string Description, int? EstimatedCalories, DateTime? LoggedAtUtc);

public sealed record MealLogDto(Guid Id, string MealType, string Description, int? EstimatedCalories, DateTime LoggedAtUtc);

public sealed record HealthSummaryDto(
    decimal? LatestWeightKg,
    DateTime? LatestWeightAtUtc,
    int TodayWaterMl,
    int DailyWaterTargetMl,
    int TodayMealCount,
    int TodayEstimatedCalories);
