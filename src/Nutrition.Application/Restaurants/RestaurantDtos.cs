namespace Nutrition.Application.Restaurants;

public sealed record RegisterOwnerRequest(
    string FullName,
    string Email,
    string Password,
    string BusinessContactName,
    string? BusinessPhone);

public sealed record UpsertRestaurantRequest(
    string NameEn,
    string NameAr,
    string? DescriptionEn,
    string? DescriptionAr,
    string CityArea,
    string AddressLine,
    double Latitude,
    double Longitude,
    string? Phone);

public sealed record UpsertOfferRequest(
    Guid RestaurantId,
    string TitleEn,
    string TitleAr,
    string? DescriptionEn,
    string? DescriptionAr,
    string? DiscountLabel,
    DateTime StartsAtUtc,
    DateTime EndsAtUtc);

public sealed record RestaurantMenuItemDto(
    Guid Id,
    string NameEn,
    string NameAr,
    int Calories,
    int ProteinG,
    int CarbsG,
    int FatG,
    decimal PriceEgp);

public sealed record RestaurantListItemDto(
    Guid Id,
    string NameEn,
    string NameAr,
    string CityArea,
    string AddressLine,
    double Latitude,
    double Longitude,
    double? DistanceMeters,
    string? Phone,
    string? ImageUrl,
    string ApprovalStatus,
    bool IsActive,
    int ActiveOfferCount,
    IReadOnlyList<RestaurantMenuItemDto>? MenuItems = null);

public sealed record RestaurantOfferDto(
    Guid Id,
    Guid RestaurantId,
    string RestaurantNameEn,
    string RestaurantNameAr,
    string TitleEn,
    string TitleAr,
    string? DescriptionEn,
    string? DescriptionAr,
    string? DiscountLabel,
    DateTime StartsAtUtc,
    DateTime EndsAtUtc,
    string ApprovalStatus,
    bool IsActive);

public sealed record RestaurantDetailDto(
    Guid Id,
    string NameEn,
    string NameAr,
    string? DescriptionEn,
    string? DescriptionAr,
    string CityArea,
    string AddressLine,
    double Latitude,
    double Longitude,
    string? Phone,
    string? ImageUrl,
    IReadOnlyList<RestaurantOfferDto> ActiveOffers,
    IReadOnlyList<RestaurantMenuItemDto>? MenuItems = null);
