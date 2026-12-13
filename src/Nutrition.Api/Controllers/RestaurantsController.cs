using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Nutrition.Application.Common.Models;
using Nutrition.Application.Restaurants;

namespace Nutrition.Api.Controllers;

[ApiController]
[AllowAnonymous]
[Route("api/v1")]
public sealed class RestaurantsController : ControllerBase
{
    private readonly IRestaurantService _restaurantService;

    public RestaurantsController(IRestaurantService restaurantService)
    {
        _restaurantService = restaurantService;
    }

    [HttpGet("restaurants/areas")]
    public Task<IReadOnlyList<string>> GetAreas(CancellationToken ct) =>
        _restaurantService.GetAreasAsync(ct);

    [HttpGet("restaurants/nearby")]
    public Task<PagedResult<RestaurantListItemDto>> GetNearby(
        [FromQuery] double? lat,
        [FromQuery] double? lng,
        [FromQuery] string? cityArea,
        [FromQuery] string? search,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken ct = default) =>
        _restaurantService.GetNearbyAsync(lat, lng, cityArea, search, page, pageSize, ct);

    [HttpGet("restaurants/{id:guid}")]
    public Task<RestaurantDetailDto> GetDetail(Guid id, CancellationToken ct) =>
        _restaurantService.GetDetailAsync(id, ct);

    [HttpGet("offers/active")]
    public Task<IReadOnlyList<RestaurantOfferDto>> GetActiveOffers([FromQuery] string? cityArea, CancellationToken ct) =>
        _restaurantService.GetActiveOffersAsync(cityArea, ct);
}
