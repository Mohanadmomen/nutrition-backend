using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Nutrition.Application.Common.Interfaces;
using Nutrition.Domain.Entities;
using Nutrition.Domain.Enums;
using Nutrition.Domain.Exceptions;

namespace Nutrition.Application.HealthTracking;

public interface IHealthTrackingService
{
    Task<HealthSummaryDto> GetTodaySummaryAsync(Guid patientId, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<WeightLogDto>> GetWeightLogsAsync(Guid patientId, int days = 90, CancellationToken cancellationToken = default);
    Task<WeightLogDto> AddWeightLogAsync(Guid patientId, LogWeightRequest request, CancellationToken cancellationToken = default);
    Task DeleteWeightLogAsync(Guid patientId, Guid id, CancellationToken cancellationToken = default);

    Task<WaterGoalDto> GetWaterGoalAsync(Guid patientId, CancellationToken cancellationToken = default);
    Task<WaterGoalDto> UpdateWaterGoalAsync(Guid patientId, UpdateWaterGoalRequest request, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<WaterLogDto>> GetWaterLogsAsync(Guid patientId, DateOnly? cairoDate = null, CancellationToken cancellationToken = default);
    Task<WaterLogDto> AddWaterLogAsync(Guid patientId, LogWaterRequest request, CancellationToken cancellationToken = default);
    Task DeleteWaterLogAsync(Guid patientId, Guid id, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<MealLogDto>> GetMealLogsAsync(Guid patientId, DateOnly? cairoDate = null, CancellationToken cancellationToken = default);
    Task<MealLogDto> AddMealLogAsync(Guid patientId, LogMealRequest request, CancellationToken cancellationToken = default);
    Task DeleteMealLogAsync(Guid patientId, Guid id, CancellationToken cancellationToken = default);

    Task<PatientHealthProfileDto> GetProfileAsync(Guid patientId, CancellationToken cancellationToken = default);
    Task<PatientHealthProfileDto> UpdateProfileAsync(Guid patientId, UpdatePatientHealthProfileRequest request, CancellationToken cancellationToken = default);
}

public sealed class HealthTrackingService : IHealthTrackingService
{
    private static readonly TimeZoneInfo CairoTz = ResolveCairoTimeZone();

    private readonly IAppDbContext _db;
    private readonly IClock _clock;
    private readonly IValidator<LogWeightRequest> _weightValidator;
    private readonly IValidator<UpdateWaterGoalRequest> _waterGoalValidator;
    private readonly IValidator<LogWaterRequest> _waterLogValidator;
    private readonly IValidator<LogMealRequest> _mealValidator;
    private readonly IValidator<UpdatePatientHealthProfileRequest> _profileValidator;

    public HealthTrackingService(
        IAppDbContext db,
        IClock clock,
        IValidator<LogWeightRequest> weightValidator,
        IValidator<UpdateWaterGoalRequest> waterGoalValidator,
        IValidator<LogWaterRequest> waterLogValidator,
        IValidator<LogMealRequest> mealValidator,
        IValidator<UpdatePatientHealthProfileRequest> profileValidator)
    {
        _db = db;
        _clock = clock;
        _weightValidator = weightValidator;
        _waterGoalValidator = waterGoalValidator;
        _waterLogValidator = waterLogValidator;
        _mealValidator = mealValidator;
        _profileValidator = profileValidator;
    }

    public async Task<HealthSummaryDto> GetTodaySummaryAsync(Guid patientId, CancellationToken cancellationToken = default)
    {
        var (dayStartUtc, dayEndUtc) = GetCairoDayBoundsUtc(_clock.UtcNow, null);

        var latestWeight = await _db.WeightLogs.AsNoTracking()
            .Where(w => w.PatientId == patientId)
            .OrderByDescending(w => w.LoggedAtUtc)
            .Select(w => new { w.WeightKg, w.LoggedAtUtc })
            .FirstOrDefaultAsync(cancellationToken);

        var earliestWeight = await _db.WeightLogs.AsNoTracking()
            .Where(w => w.PatientId == patientId)
            .OrderBy(w => w.LoggedAtUtc)
            .Select(w => (decimal?)w.WeightKg)
            .FirstOrDefaultAsync(cancellationToken);

        var profile = await _db.PatientHealthProfiles.AsNoTracking()
            .FirstOrDefaultAsync(p => p.PatientId == patientId, cancellationToken);

        var goal = await _db.WaterGoals.AsNoTracking()
            .FirstOrDefaultAsync(g => g.PatientId == patientId, cancellationToken);

        var todayWater = await _db.WaterLogs.AsNoTracking()
            .Where(w => w.PatientId == patientId && w.LoggedAtUtc >= dayStartUtc && w.LoggedAtUtc < dayEndUtc)
            .SumAsync(w => (int?)w.AmountMl, cancellationToken) ?? 0;

        var todayMeals = await _db.MealLogs.AsNoTracking()
            .Where(m => m.PatientId == patientId && m.LoggedAtUtc >= dayStartUtc && m.LoggedAtUtc < dayEndUtc)
            .Select(m => new { m.EstimatedCalories, m.ProteinG, m.CarbsG, m.FatG })
            .ToListAsync(cancellationToken);

        return new HealthSummaryDto(
            latestWeight?.WeightKg,
            latestWeight?.LoggedAtUtc,
            todayWater,
            goal?.DailyTargetMl ?? 2500,
            todayMeals.Count,
            todayMeals.Sum(c => c.EstimatedCalories ?? 0),
            profile?.StartingWeightKg ?? earliestWeight,
            profile?.TargetWeightKg,
            profile?.DailyCalorieTarget ?? 1950,
            todayMeals.Sum(c => c.ProteinG ?? 0),
            profile?.ProteinTargetG ?? 140,
            todayMeals.Sum(c => c.CarbsG ?? 0),
            profile?.CarbsTargetG ?? 200,
            todayMeals.Sum(c => c.FatG ?? 0),
            profile?.FatTargetG ?? 60);
    }

    public async Task<IReadOnlyList<WeightLogDto>> GetWeightLogsAsync(
        Guid patientId,
        int days = 90,
        CancellationToken cancellationToken = default)
    {
        var cutoff = _clock.UtcNow.AddDays(-Math.Clamp(days, 1, 3650));
        return await _db.WeightLogs.AsNoTracking()
            .Where(w => w.PatientId == patientId && w.LoggedAtUtc >= cutoff)
            .OrderBy(w => w.LoggedAtUtc)
            .Select(w => new WeightLogDto(w.Id, w.WeightKg, w.LoggedAtUtc, w.Note))
            .ToListAsync(cancellationToken);
    }

    public async Task<WeightLogDto> AddWeightLogAsync(
        Guid patientId,
        LogWeightRequest request,
        CancellationToken cancellationToken = default)
    {
        await ValidateOrThrowAsync(_weightValidator, request, cancellationToken);

        var entity = new WeightLog
        {
            Id = Guid.NewGuid(),
            PatientId = patientId,
            WeightKg = Math.Round(request.WeightKg, 2, MidpointRounding.AwayFromZero),
            LoggedAtUtc = request.LoggedAtUtc.HasValue
                ? DateTime.SpecifyKind(request.LoggedAtUtc.Value, DateTimeKind.Utc)
                : _clock.UtcNow,
            Note = string.IsNullOrWhiteSpace(request.Note) ? null : request.Note.Trim()
        };

        _db.WeightLogs.Add(entity);
        await _db.SaveChangesAsync(cancellationToken);
        return new WeightLogDto(entity.Id, entity.WeightKg, entity.LoggedAtUtc, entity.Note);
    }

    public async Task DeleteWeightLogAsync(Guid patientId, Guid id, CancellationToken cancellationToken = default)
    {
        // Strict tenant isolation: only deletes if PatientId == currentUserId.
        var entity = await _db.WeightLogs
            .FirstOrDefaultAsync(w => w.Id == id && w.PatientId == patientId, cancellationToken)
            ?? throw DomainException.NotFound("weight-log-not-found", "Weight entry not found.");

        _db.WeightLogs.Remove(entity);
        await _db.SaveChangesAsync(cancellationToken);
    }

    public async Task<WaterGoalDto> GetWaterGoalAsync(Guid patientId, CancellationToken cancellationToken = default)
    {
        var goal = await _db.WaterGoals.AsNoTracking()
            .FirstOrDefaultAsync(g => g.PatientId == patientId, cancellationToken);

        return goal is null
            ? new WaterGoalDto(2500, true, 120, "22:00", "08:00")
            : new WaterGoalDto(
                goal.DailyTargetMl,
                goal.ReminderEnabled,
                goal.ReminderIntervalMinutes,
                goal.QuietHoursStartLocal.ToString("HH:mm"),
                goal.QuietHoursEndLocal.ToString("HH:mm"));
    }

    public async Task<WaterGoalDto> UpdateWaterGoalAsync(
        Guid patientId,
        UpdateWaterGoalRequest request,
        CancellationToken cancellationToken = default)
    {
        await ValidateOrThrowAsync(_waterGoalValidator, request, cancellationToken);

        var start = TimeOnly.Parse(request.QuietHoursStartLocal);
        var end = TimeOnly.Parse(request.QuietHoursEndLocal);
        var now = _clock.UtcNow;

        var goal = await _db.WaterGoals.FirstOrDefaultAsync(g => g.PatientId == patientId, cancellationToken);
        if (goal is null)
        {
            goal = new WaterGoal
            {
                PatientId = patientId,
                DailyTargetMl = request.DailyTargetMl,
                ReminderEnabled = request.ReminderEnabled,
                ReminderIntervalMinutes = request.ReminderIntervalMinutes,
                QuietHoursStartLocal = start,
                QuietHoursEndLocal = end,
                UpdatedAtUtc = now
            };
            _db.WaterGoals.Add(goal);
        }
        else
        {
            goal.DailyTargetMl = request.DailyTargetMl;
            goal.ReminderEnabled = request.ReminderEnabled;
            goal.ReminderIntervalMinutes = request.ReminderIntervalMinutes;
            goal.QuietHoursStartLocal = start;
            goal.QuietHoursEndLocal = end;
            goal.UpdatedAtUtc = now;
        }

        await _db.SaveChangesAsync(cancellationToken);
        return new WaterGoalDto(
            goal.DailyTargetMl,
            goal.ReminderEnabled,
            goal.ReminderIntervalMinutes,
            goal.QuietHoursStartLocal.ToString("HH:mm"),
            goal.QuietHoursEndLocal.ToString("HH:mm"));
    }

    public async Task<IReadOnlyList<WaterLogDto>> GetWaterLogsAsync(
        Guid patientId,
        DateOnly? cairoDate = null,
        CancellationToken cancellationToken = default)
    {
        var (startUtc, endUtc) = GetCairoDayBoundsUtc(_clock.UtcNow, cairoDate);
        return await _db.WaterLogs.AsNoTracking()
            .Where(w => w.PatientId == patientId && w.LoggedAtUtc >= startUtc && w.LoggedAtUtc < endUtc)
            .OrderByDescending(w => w.LoggedAtUtc)
            .Select(w => new WaterLogDto(w.Id, w.AmountMl, w.LoggedAtUtc))
            .ToListAsync(cancellationToken);
    }

    public async Task<WaterLogDto> AddWaterLogAsync(
        Guid patientId,
        LogWaterRequest request,
        CancellationToken cancellationToken = default)
    {
        await ValidateOrThrowAsync(_waterLogValidator, request, cancellationToken);

        var entity = new WaterLog
        {
            Id = Guid.NewGuid(),
            PatientId = patientId,
            AmountMl = request.AmountMl,
            LoggedAtUtc = request.LoggedAtUtc.HasValue
                ? DateTime.SpecifyKind(request.LoggedAtUtc.Value, DateTimeKind.Utc)
                : _clock.UtcNow
        };

        _db.WaterLogs.Add(entity);
        await _db.SaveChangesAsync(cancellationToken);
        return new WaterLogDto(entity.Id, entity.AmountMl, entity.LoggedAtUtc);
    }

    public async Task DeleteWaterLogAsync(Guid patientId, Guid id, CancellationToken cancellationToken = default)
    {
        var entity = await _db.WaterLogs
            .FirstOrDefaultAsync(w => w.Id == id && w.PatientId == patientId, cancellationToken)
            ?? throw DomainException.NotFound("water-log-not-found", "Water entry not found.");

        _db.WaterLogs.Remove(entity);
        await _db.SaveChangesAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<MealLogDto>> GetMealLogsAsync(
        Guid patientId,
        DateOnly? cairoDate = null,
        CancellationToken cancellationToken = default)
    {
        var (startUtc, endUtc) = GetCairoDayBoundsUtc(_clock.UtcNow, cairoDate);
        return await _db.MealLogs.AsNoTracking()
            .Where(m => m.PatientId == patientId && m.LoggedAtUtc >= startUtc && m.LoggedAtUtc < endUtc)
            .OrderByDescending(m => m.LoggedAtUtc)
            .Select(m => new MealLogDto(m.Id, m.MealType.ToString(), m.Description, m.EstimatedCalories, m.LoggedAtUtc, m.ProteinG, m.CarbsG, m.FatG))
            .ToListAsync(cancellationToken);
    }

    public async Task<MealLogDto> AddMealLogAsync(
        Guid patientId,
        LogMealRequest request,
        CancellationToken cancellationToken = default)
    {
        await ValidateOrThrowAsync(_mealValidator, request, cancellationToken);

        var entity = new MealLog
        {
            Id = Guid.NewGuid(),
            PatientId = patientId,
            MealType = Enum.Parse<MealType>(request.MealType, ignoreCase: true),
            Description = request.Description.Trim(),
            EstimatedCalories = request.EstimatedCalories,
            ProteinG = request.ProteinG,
            CarbsG = request.CarbsG,
            FatG = request.FatG,
            LoggedAtUtc = request.LoggedAtUtc.HasValue
                ? DateTime.SpecifyKind(request.LoggedAtUtc.Value, DateTimeKind.Utc)
                : _clock.UtcNow
        };

        _db.MealLogs.Add(entity);
        await _db.SaveChangesAsync(cancellationToken);
        return new MealLogDto(entity.Id, entity.MealType.ToString(), entity.Description, entity.EstimatedCalories, entity.LoggedAtUtc, entity.ProteinG, entity.CarbsG, entity.FatG);
    }

    public async Task DeleteMealLogAsync(Guid patientId, Guid id, CancellationToken cancellationToken = default)
    {
        var entity = await _db.MealLogs
            .FirstOrDefaultAsync(m => m.Id == id && m.PatientId == patientId, cancellationToken)
            ?? throw DomainException.NotFound("meal-log-not-found", "Meal entry not found.");

        _db.MealLogs.Remove(entity);
        await _db.SaveChangesAsync(cancellationToken);
    }

    public async Task<PatientHealthProfileDto> GetProfileAsync(Guid patientId, CancellationToken cancellationToken = default)
    {
        var p = await _db.PatientHealthProfiles.AsNoTracking()
            .FirstOrDefaultAsync(x => x.PatientId == patientId, cancellationToken);

        return p is null
            ? new PatientHealthProfileDto(null, null, null, 1950, 140, 200, 60, null, null, null)
            : new PatientHealthProfileDto(
                p.HeightCm,
                p.StartingWeightKg,
                p.TargetWeightKg,
                p.DailyCalorieTarget,
                p.ProteinTargetG,
                p.CarbsTargetG,
                p.FatTargetG,
                p.GoalSummary,
                p.Allergies,
                p.MedicalNotes);
    }

    public async Task<PatientHealthProfileDto> UpdateProfileAsync(
        Guid patientId,
        UpdatePatientHealthProfileRequest request,
        CancellationToken cancellationToken = default)
    {
        await ValidateOrThrowAsync(_profileValidator, request, cancellationToken);

        var now = _clock.UtcNow;
        var entity = await _db.PatientHealthProfiles
            .FirstOrDefaultAsync(x => x.PatientId == patientId, cancellationToken);

        if (entity is null)
        {
            entity = new PatientHealthProfile
            {
                PatientId = patientId,
                HeightCm = request.HeightCm,
                StartingWeightKg = request.StartingWeightKg,
                TargetWeightKg = request.TargetWeightKg,
                DailyCalorieTarget = request.DailyCalorieTarget,
                ProteinTargetG = request.ProteinTargetG,
                CarbsTargetG = request.CarbsTargetG,
                FatTargetG = request.FatTargetG,
                GoalSummary = string.IsNullOrWhiteSpace(request.GoalSummary) ? null : request.GoalSummary.Trim(),
                Allergies = string.IsNullOrWhiteSpace(request.Allergies) ? null : request.Allergies.Trim(),
                MedicalNotes = string.IsNullOrWhiteSpace(request.MedicalNotes) ? null : request.MedicalNotes.Trim(),
                UpdatedAtUtc = now
            };
            _db.PatientHealthProfiles.Add(entity);
        }
        else
        {
            entity.HeightCm = request.HeightCm;
            entity.StartingWeightKg = request.StartingWeightKg;
            entity.TargetWeightKg = request.TargetWeightKg;
            entity.DailyCalorieTarget = request.DailyCalorieTarget;
            entity.ProteinTargetG = request.ProteinTargetG;
            entity.CarbsTargetG = request.CarbsTargetG;
            entity.FatTargetG = request.FatTargetG;
            entity.GoalSummary = string.IsNullOrWhiteSpace(request.GoalSummary) ? null : request.GoalSummary.Trim();
            entity.Allergies = string.IsNullOrWhiteSpace(request.Allergies) ? null : request.Allergies.Trim();
            entity.MedicalNotes = string.IsNullOrWhiteSpace(request.MedicalNotes) ? null : request.MedicalNotes.Trim();
            entity.UpdatedAtUtc = now;
        }

        await _db.SaveChangesAsync(cancellationToken);
        return new PatientHealthProfileDto(
            entity.HeightCm,
            entity.StartingWeightKg,
            entity.TargetWeightKg,
            entity.DailyCalorieTarget,
            entity.ProteinTargetG,
            entity.CarbsTargetG,
            entity.FatTargetG,
            entity.GoalSummary,
            entity.Allergies,
            entity.MedicalNotes);
    }

    private static (DateTime StartUtc, DateTime EndUtc) GetCairoDayBoundsUtc(DateTime utcNow, DateOnly? cairoDate)
    {
        var targetDate = cairoDate ?? DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(utcNow, CairoTz));
        var startLocal = targetDate.ToDateTime(TimeOnly.MinValue, DateTimeKind.Unspecified);
        var endLocal = targetDate.AddDays(1).ToDateTime(TimeOnly.MinValue, DateTimeKind.Unspecified);
        return (TimeZoneInfo.ConvertTimeToUtc(startLocal, CairoTz), TimeZoneInfo.ConvertTimeToUtc(endLocal, CairoTz));
    }

    private static TimeZoneInfo ResolveCairoTimeZone()
    {
        try { return TimeZoneInfo.FindSystemTimeZoneById("Africa/Cairo"); }
        catch (TimeZoneNotFoundException) { return TimeZoneInfo.FindSystemTimeZoneById("Egypt Standard Time"); }
    }

    private static async Task ValidateOrThrowAsync<T>(IValidator<T> validator, T instance, CancellationToken cancellationToken)
    {
        var result = await validator.ValidateAsync(instance, cancellationToken);
        if (!result.IsValid)
        {
            var errors = result.Errors
                .GroupBy(e => e.PropertyName)
                .ToDictionary(g => g.Key, g => g.Select(e => e.ErrorMessage).ToArray());
            throw DomainException.BadRequest("validation-error", "One or more validation errors occurred.", errors);
        }
    }
}
