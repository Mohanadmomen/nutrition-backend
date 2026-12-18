using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Nutrition.Application.Common.Interfaces;
using Nutrition.Application.HealthTracking;
using Nutrition.Domain.Enums;

namespace Nutrition.Api.Controllers;

[ApiController]
[Authorize(Roles = UserRoles.Patient)]
[Route("api/v1/health")]
public sealed class HealthTrackingController : ControllerBase
{
    private readonly IHealthTrackingService _healthService;
    private readonly ICurrentUserService _currentUser;

    public HealthTrackingController(IHealthTrackingService healthService, ICurrentUserService currentUser)
    {
        _healthService = healthService;
        _currentUser = currentUser;
    }

    [HttpGet("summary")]
    public Task<HealthSummaryDto> GetSummary(CancellationToken ct) =>
        _healthService.GetTodaySummaryAsync(_currentUser.UserId!.Value, ct);

    [HttpGet("weights")]
    public Task<IReadOnlyList<WeightLogDto>> GetWeights([FromQuery] int days = 90, CancellationToken ct = default) =>
        _healthService.GetWeightLogsAsync(_currentUser.UserId!.Value, days, ct);

    [HttpPost("weights")]
    public async Task<ActionResult<WeightLogDto>> AddWeight([FromBody] LogWeightRequest request, CancellationToken ct)
    {
        var created = await _healthService.AddWeightLogAsync(_currentUser.UserId!.Value, request, ct);
        return StatusCode(StatusCodes.Status201Created, created);
    }

    [HttpDelete("weights/{id:guid}")]
    public async Task<IActionResult> DeleteWeight(Guid id, CancellationToken ct)
    {
        await _healthService.DeleteWeightLogAsync(_currentUser.UserId!.Value, id, ct);
        return NoContent();
    }

    [HttpGet("water/goal")]
    public Task<WaterGoalDto> GetWaterGoal(CancellationToken ct) =>
        _healthService.GetWaterGoalAsync(_currentUser.UserId!.Value, ct);

    [HttpPut("water/goal")]
    public Task<WaterGoalDto> UpdateWaterGoal([FromBody] UpdateWaterGoalRequest request, CancellationToken ct) =>
        _healthService.UpdateWaterGoalAsync(_currentUser.UserId!.Value, request, ct);

    [HttpGet("water/logs")]
    public Task<IReadOnlyList<WaterLogDto>> GetWaterLogs([FromQuery] DateOnly? date, CancellationToken ct) =>
        _healthService.GetWaterLogsAsync(_currentUser.UserId!.Value, date, ct);

    [HttpPost("water/logs")]
    public async Task<ActionResult<WaterLogDto>> AddWaterLog([FromBody] LogWaterRequest request, CancellationToken ct)
    {
        var created = await _healthService.AddWaterLogAsync(_currentUser.UserId!.Value, request, ct);
        return StatusCode(StatusCodes.Status201Created, created);
    }

    [HttpDelete("water/logs/{id:guid}")]
    public async Task<IActionResult> DeleteWaterLog(Guid id, CancellationToken ct)
    {
        await _healthService.DeleteWaterLogAsync(_currentUser.UserId!.Value, id, ct);
        return NoContent();
    }

    [HttpGet("meals")]
    public Task<IReadOnlyList<MealLogDto>> GetMeals([FromQuery] DateOnly? date, CancellationToken ct) =>
        _healthService.GetMealLogsAsync(_currentUser.UserId!.Value, date, ct);

    [HttpPost("meals")]
    public async Task<ActionResult<MealLogDto>> AddMeal([FromBody] LogMealRequest request, CancellationToken ct)
    {
        var created = await _healthService.AddMealLogAsync(_currentUser.UserId!.Value, request, ct);
        return StatusCode(StatusCodes.Status201Created, created);
    }

    [HttpDelete("meals/{id:guid}")]
    public async Task<IActionResult> DeleteMeal(Guid id, CancellationToken ct)
    {
        await _healthService.DeleteMealLogAsync(_currentUser.UserId!.Value, id, ct);
        return NoContent();
    }

    [HttpGet("profile")]
    public Task<PatientHealthProfileDto> GetProfile(CancellationToken ct) =>
        _healthService.GetProfileAsync(_currentUser.UserId!.Value, ct);

    [HttpPut("profile")]
    public Task<PatientHealthProfileDto> UpdateProfile([FromBody] UpdatePatientHealthProfileRequest request, CancellationToken ct) =>
        _healthService.UpdateProfileAsync(_currentUser.UserId!.Value, request, ct);
}
