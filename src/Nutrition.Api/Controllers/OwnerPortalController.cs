using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Nutrition.Application.Common.Interfaces;
using Nutrition.Application.Restaurants;
using Nutrition.Domain.Enums;

namespace Nutrition.Api.Controllers;

[ApiController]
[Authorize(Roles = UserRoles.RestaurantOwner)]
[Route("api/v1/owner")]
public sealed class OwnerPortalController : ControllerBase
{
    private readonly IRestaurantService _restaurantService;
    private readonly ICurrentUserService _currentUser;

    public OwnerPortalController(IRestaurantService restaurantService, ICurrentUserService currentUser)
    {
        _restaurantService = restaurantService;
        _currentUser = currentUser;
    }

    [HttpGet("restaurants")]
    public Task<IReadOnlyList<RestaurantListItemDto>> GetMyRestaurants(CancellationToken ct) =>
        _restaurantService.GetOwnerRestaurantsAsync(_currentUser.UserId!.Value, ct);

    [HttpPost("restaurants")]
    public async Task<ActionResult<RestaurantListItemDto>> CreateRestaurant(
        [FromBody] UpsertRestaurantRequest request,
        CancellationToken ct)
    {
        var created = await _restaurantService.CreateOwnerRestaurantAsync(
            _currentUser.UserId!.Value, request, null, null, ct);
        return StatusCode(StatusCodes.Status201Created, created);
    }

    [HttpPut("restaurants/{id:guid}")]
    public Task<RestaurantListItemDto> UpdateRestaurant(
        Guid id,
        [FromBody] UpsertRestaurantRequest request,
        CancellationToken ct) =>
        _restaurantService.UpdateOwnerRestaurantAsync(_currentUser.UserId!.Value, id, request, ct);

    [HttpPost("restaurants/{id:guid}/deactivate")]
    public async Task<IActionResult> DeactivateRestaurant(Guid id, CancellationToken ct)
    {
        await _restaurantService.DeactivateOwnerRestaurantAsync(_currentUser.UserId!.Value, id, ct);
        return NoContent();
    }

    [HttpGet("offers")]
    public Task<IReadOnlyList<RestaurantOfferDto>> GetMyOffers(CancellationToken ct) =>
        _restaurantService.GetOwnerOffersAsync(_currentUser.UserId!.Value, ct);

    [HttpPost("offers")]
    public async Task<ActionResult<RestaurantOfferDto>> CreateOffer(
        [FromBody] UpsertOfferRequest request,
        CancellationToken ct)
    {
        var created = await _restaurantService.CreateOwnerOfferAsync(_currentUser.UserId!.Value, request, ct);
        return StatusCode(StatusCodes.Status201Created, created);
    }

    [HttpPost("offers/{id:guid}/deactivate")]
    public async Task<IActionResult> DeactivateOffer(Guid id, CancellationToken ct)
    {
        await _restaurantService.DeactivateOwnerOfferAsync(_currentUser.UserId!.Value, id, ct);
        return NoContent();
    }
}
