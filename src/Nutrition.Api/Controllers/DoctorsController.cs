using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Nutrition.Application.Bookings;
using Nutrition.Application.Common.Interfaces;
using Nutrition.Application.Common.Models;
using Nutrition.Application.Doctors;
using Nutrition.Domain.Enums;

namespace Nutrition.Api.Controllers;

[ApiController]
[Route("api/v1/doctors")]
public sealed class DoctorsController : ControllerBase
{
    private readonly IDoctorDirectoryService _directoryService;
    private readonly IReviewService _reviewService;
    private readonly ICurrentUserService _currentUser;

    public DoctorsController(
        IDoctorDirectoryService directoryService,
        IReviewService reviewService,
        ICurrentUserService currentUser)
    {
        _directoryService = directoryService;
        _reviewService = reviewService;
        _currentUser = currentUser;
    }

    [AllowAnonymous]
    [HttpGet]
    [ProducesResponseType(typeof(PagedResult<DoctorListItemDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<PagedResult<DoctorListItemDto>>> Browse(
        [FromQuery] string? specialty,
        [FromQuery] decimal? minRating,
        [FromQuery] decimal? maxPrice,
        [FromQuery] string? search,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        var result = await _directoryService.BrowseDoctorsAsync(
            new DoctorDirectoryQuery(specialty, minRating, maxPrice, search, page, pageSize),
            cancellationToken);
        return Ok(result);
    }

    [AllowAnonymous]
    [HttpGet("{doctorId:guid}")]
    [ProducesResponseType(typeof(DoctorDetailDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<DoctorDetailDto>> GetDetail(
        Guid doctorId,
        CancellationToken cancellationToken)
    {
        var detail = await _directoryService.GetDoctorDetailAsync(doctorId, cancellationToken);
        return Ok(detail);
    }

    [AllowAnonymous]
    [HttpGet("{doctorId:guid}/slots")]
    [ProducesResponseType(typeof(IReadOnlyList<DoctorSlotDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<DoctorSlotDto>>> GetSlots(
        Guid doctorId,
        [FromQuery] DateTime? fromUtc,
        [FromQuery] DateTime? toUtc,
        CancellationToken cancellationToken)
    {
        var slots = await _directoryService.GetAvailableSlotsAsync(doctorId, fromUtc, toUtc, cancellationToken);
        return Ok(slots);
    }

    [AllowAnonymous]
    [HttpGet("{doctorId:guid}/reviews")]
    [ProducesResponseType(typeof(PagedResult<DoctorReviewDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<PagedResult<DoctorReviewDto>>> GetReviews(
        Guid doctorId,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        var reviews = await _reviewService.GetDoctorReviewsAsync(doctorId, page, pageSize, cancellationToken);
        return Ok(reviews);
    }

    [Authorize(Roles = UserRoles.Patient)]
    [HttpGet("favorites")]
    [ProducesResponseType(typeof(IReadOnlyList<Guid>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<Guid>>> GetFavorites(CancellationToken cancellationToken)
    {
        var ids = await _directoryService.GetFavoriteDoctorIdsAsync(_currentUser.UserId!.Value, cancellationToken);
        return Ok(ids);
    }

    [Authorize(Roles = UserRoles.Patient)]
    [HttpPost("{doctorId:guid}/favorite")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<ActionResult<object>> ToggleFavorite(Guid doctorId, CancellationToken cancellationToken)
    {
        var isFavorite = await _directoryService.ToggleFavoriteDoctorAsync(_currentUser.UserId!.Value, doctorId, cancellationToken);
        return Ok(new { isFavorite });
    }
}
