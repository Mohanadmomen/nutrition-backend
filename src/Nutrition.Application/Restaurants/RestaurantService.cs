using FluentValidation;
using Microsoft.EntityFrameworkCore;
using NetTopologySuite.Geometries;
using Nutrition.Application.Common.Interfaces;
using Nutrition.Application.Common.Models;
using Nutrition.Application.Files;
using Nutrition.Domain.Entities;
using Nutrition.Domain.Enums;
using Nutrition.Domain.Exceptions;

namespace Nutrition.Application.Restaurants;

public interface IRestaurantService
{
    // Public / Patient discovery
    Task<IReadOnlyList<string>> GetAreasAsync(CancellationToken cancellationToken = default);
    Task<PagedResult<RestaurantListItemDto>> GetNearbyAsync(double? lat, double? lng, string? cityArea, string? search, int page, int pageSize, CancellationToken cancellationToken = default);
    Task<RestaurantDetailDto> GetDetailAsync(Guid id, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<RestaurantOfferDto>> GetActiveOffersAsync(string? cityArea = null, CancellationToken cancellationToken = default);

    // Owner self-registration & portal
    Task<Guid> RegisterOwnerAsync(RegisterOwnerRequest request, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<RestaurantListItemDto>> GetOwnerRestaurantsAsync(Guid ownerId, CancellationToken cancellationToken = default);
    Task<RestaurantListItemDto> CreateOwnerRestaurantAsync(Guid ownerId, UpsertRestaurantRequest request, Stream? imageStream, string? imageFileName, CancellationToken cancellationToken = default);
    Task<RestaurantListItemDto> UpdateOwnerRestaurantAsync(Guid ownerId, Guid restaurantId, UpsertRestaurantRequest request, CancellationToken cancellationToken = default);
    Task DeactivateOwnerRestaurantAsync(Guid ownerId, Guid restaurantId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<RestaurantOfferDto>> GetOwnerOffersAsync(Guid ownerId, CancellationToken cancellationToken = default);
    Task<RestaurantOfferDto> CreateOwnerOfferAsync(Guid ownerId, UpsertOfferRequest request, CancellationToken cancellationToken = default);
    Task DeactivateOwnerOfferAsync(Guid ownerId, Guid offerId, CancellationToken cancellationToken = default);

    // Admin management
    Task<IReadOnlyList<RestaurantListItemDto>> GetAllRestaurantsForAdminAsync(CancellationToken cancellationToken = default);
    Task<RestaurantListItemDto> CreateAdminRestaurantAsync(Guid adminId, UpsertRestaurantRequest request, string? ipAddress, CancellationToken cancellationToken = default);
    Task ApproveRestaurantAsync(Guid adminId, Guid restaurantId, string? ipAddress, CancellationToken cancellationToken = default);
    Task RejectRestaurantAsync(Guid adminId, Guid restaurantId, string reason, string? ipAddress, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<RestaurantOfferDto>> GetAllOffersForAdminAsync(CancellationToken cancellationToken = default);
    Task<RestaurantOfferDto> CreateAdminOfferAsync(Guid adminId, UpsertOfferRequest request, string? ipAddress, CancellationToken cancellationToken = default);
    Task ApproveOfferAsync(Guid adminId, Guid offerId, string? ipAddress, CancellationToken cancellationToken = default);
    Task RejectOfferAsync(Guid adminId, Guid offerId, string reason, string? ipAddress, CancellationToken cancellationToken = default);
}

public sealed class RestaurantService : IRestaurantService
{
    private readonly IAppDbContext _db;
    private readonly IIdentityAuthStore _identityStore;
    private readonly IFileService _fileService;
    private readonly IAuditLogger _audit;
    private readonly IClock _clock;
    private readonly IValidator<UpsertRestaurantRequest> _restaurantValidator;
    private readonly IValidator<UpsertOfferRequest> _offerValidator;

    public RestaurantService(
        IAppDbContext db,
        IIdentityAuthStore identityStore,
        IFileService fileService,
        IAuditLogger audit,
        IClock clock,
        IValidator<UpsertRestaurantRequest> restaurantValidator,
        IValidator<UpsertOfferRequest> offerValidator)
    {
        _db = db;
        _identityStore = identityStore;
        _fileService = fileService;
        _audit = audit;
        _clock = clock;
        _restaurantValidator = restaurantValidator;
        _offerValidator = offerValidator;
    }

    public async Task<IReadOnlyList<string>> GetAreasAsync(CancellationToken cancellationToken = default) =>
        await _db.Restaurants
            .AsNoTracking()
            .Where(r => r.ApprovalStatus == ApprovalStatus.Approved && r.IsActive)
            .Select(r => r.CityArea)
            .Distinct()
            .OrderBy(a => a)
            .ToListAsync(cancellationToken);

    public async Task<PagedResult<RestaurantListItemDto>> GetNearbyAsync(
        double? lat,
        double? lng,
        string? cityArea,
        string? search,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        var (safePage, safeSize) = PagedResult<RestaurantListItemDto>.Normalize(page, pageSize);
        var now = _clock.UtcNow;

        var query = _db.Restaurants
            .AsNoTracking()
            .Where(r => r.ApprovalStatus == ApprovalStatus.Approved && r.IsActive);

        if (!string.IsNullOrWhiteSpace(cityArea))
        {
            var area = cityArea.Trim();
            query = query.Where(r => r.CityArea == area);
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(r => r.NameEn.Contains(term) || r.NameAr.Contains(term) || r.CityArea.Contains(term));
        }

        var totalCount = await query.CountAsync(cancellationToken);

        List<(Restaurant Restaurant, double? Distance)> pageRows;
        if (lat.HasValue && lng.HasValue)
        {
            var userPoint = CreatePoint(lat.Value, lng.Value);
            var projected = await query
                .OrderBy(r => r.Location.Distance(userPoint))
                .Skip((safePage - 1) * safeSize)
                .Take(safeSize)
                .Select(r => new { Restaurant = r, Distance = r.Location.Distance(userPoint) })
                .ToListAsync(cancellationToken);

            pageRows = projected.Select(x => (x.Restaurant, (double?)Math.Round(x.Distance, 1))).ToList();
        }
        else
        {
            var ordered = await query
                .OrderBy(r => r.CityArea)
                .ThenBy(r => r.NameEn)
                .Skip((safePage - 1) * safeSize)
                .Take(safeSize)
                .ToListAsync(cancellationToken);

            pageRows = ordered.Select(r => (r, (double?)null)).ToList();
        }

        var ids = pageRows.Select(x => x.Restaurant.Id).ToList();
        var offerCounts = await _db.RestaurantOffers
            .AsNoTracking()
            .Where(o => ids.Contains(o.RestaurantId)
                        && o.ApprovalStatus == ApprovalStatus.Approved
                        && o.IsActive
                        && o.StartsAtUtc <= now
                        && o.EndsAtUtc >= now)
            .GroupBy(o => o.RestaurantId)
            .ToDictionaryAsync(g => g.Key, g => g.Count(), cancellationToken);

        var menuItems = await _db.RestaurantMenuItems
            .AsNoTracking()
            .Where(m => ids.Contains(m.RestaurantId) && m.IsActive)
            .OrderBy(m => m.NameEn)
            .ToListAsync(cancellationToken);

        var menusByRest = menuItems
            .GroupBy(m => m.RestaurantId)
            .ToDictionary(
                g => g.Key,
                g => (IReadOnlyList<RestaurantMenuItemDto>)g.Take(3).Select(MapMenuItem).ToList());

        var items = pageRows.Select(x => MapListItem(
            x.Restaurant,
            x.Distance,
            offerCounts.GetValueOrDefault(x.Restaurant.Id, 0),
            menusByRest.GetValueOrDefault(x.Restaurant.Id, []))).ToList();

        return new PagedResult<RestaurantListItemDto>(items, safePage, safeSize, totalCount, safePage * safeSize < totalCount);
    }

    public async Task<RestaurantDetailDto> GetDetailAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var r = await _db.Restaurants
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == id && x.ApprovalStatus == ApprovalStatus.Approved && x.IsActive, cancellationToken)
            ?? throw DomainException.NotFound("restaurant-not-found", "Restaurant was not found.");

        var now = _clock.UtcNow;
        var offers = await _db.RestaurantOffers
            .AsNoTracking()
            .Where(o => o.RestaurantId == r.Id
                        && o.ApprovalStatus == ApprovalStatus.Approved
                        && o.IsActive
                        && o.StartsAtUtc <= now
                        && o.EndsAtUtc >= now)
            .OrderBy(o => o.EndsAtUtc)
            .ToListAsync(cancellationToken);

        var menus = await _db.RestaurantMenuItems
            .AsNoTracking()
            .Where(m => m.RestaurantId == r.Id && m.IsActive)
            .OrderBy(m => m.NameEn)
            .Select(m => new RestaurantMenuItemDto(m.Id, m.NameEn, m.NameAr, m.Calories, m.ProteinG, m.CarbsG, m.FatG, m.PriceEgp))
            .ToListAsync(cancellationToken);

        return new RestaurantDetailDto(
            r.Id,
            r.NameEn,
            r.NameAr,
            r.DescriptionEn,
            r.DescriptionAr,
            r.CityArea,
            r.AddressLine,
            r.Location.Y,
            r.Location.X,
            r.Phone,
            r.ImageFileId.HasValue ? $"/api/v1/files/{r.ImageFileId.Value}" : null,
            offers.Select(o => MapOffer(o, r.NameEn, r.NameAr)).ToList(),
            menus);
    }

    public async Task<IReadOnlyList<RestaurantOfferDto>> GetActiveOffersAsync(
        string? cityArea = null,
        CancellationToken cancellationToken = default)
    {
        var now = _clock.UtcNow;

        var restaurantsQuery = _db.Restaurants
            .AsNoTracking()
            .Where(r => r.ApprovalStatus == ApprovalStatus.Approved && r.IsActive);

        if (!string.IsNullOrWhiteSpace(cityArea))
        {
            var area = cityArea.Trim();
            restaurantsQuery = restaurantsQuery.Where(r => r.CityArea == area);
        }

        var restaurants = await restaurantsQuery
            .Select(r => new { r.Id, r.NameEn, r.NameAr })
            .ToDictionaryAsync(r => r.Id, cancellationToken);

        if (restaurants.Count == 0) return [];

        var offers = await _db.RestaurantOffers
            .AsNoTracking()
            .Where(o => restaurants.Keys.Contains(o.RestaurantId)
                        && o.ApprovalStatus == ApprovalStatus.Approved
                        && o.IsActive
                        && o.StartsAtUtc <= now
                        && o.EndsAtUtc >= now)
            .OrderBy(o => o.EndsAtUtc)
            .Take(50)
            .ToListAsync(cancellationToken);

        return offers.Select(o =>
        {
            var r = restaurants[o.RestaurantId];
            return MapOffer(o, r.NameEn, r.NameAr);
        }).ToList();
    }

    public async Task<Guid> RegisterOwnerAsync(RegisterOwnerRequest request, CancellationToken cancellationToken = default)
    {
        var now = _clock.UtcNow;
        var created = await _identityStore.CreateRestaurantOwnerUserAsync(
            request.FullName.Trim(),
            request.Email.Trim(),
            request.Password,
            "ar",
            now,
            cancellationToken);

        if (!created.Succeeded || created.User is null)
        {
            throw DomainException.BadRequest("owner-register-failed", string.Join(" ", created.Errors));
        }

        _db.RestaurantOwnerProfiles.Add(new RestaurantOwnerProfile
        {
            UserId = created.User.Id,
            BusinessContactName = request.BusinessContactName.Trim(),
            BusinessPhone = string.IsNullOrWhiteSpace(request.BusinessPhone) ? null : request.BusinessPhone.Trim(),
            ApprovalStatus = ApprovalStatus.Pending,
            UpdatedAtUtc = now
        });

        await _db.SaveChangesAsync(cancellationToken);
        return created.User.Id;
    }

    public async Task<IReadOnlyList<RestaurantListItemDto>> GetOwnerRestaurantsAsync(
        Guid ownerId,
        CancellationToken cancellationToken = default)
    {
        await EnsureApprovedOwnerAsync(ownerId, cancellationToken);
        var list = await _db.Restaurants.AsNoTracking()
            .Where(r => r.OwnerUserId == ownerId)
            .OrderByDescending(r => r.UpdatedAtUtc)
            .ToListAsync(cancellationToken);

        return list.Select(r => MapListItem(r, null, 0)).ToList();
    }

    public async Task<RestaurantListItemDto> CreateOwnerRestaurantAsync(
        Guid ownerId,
        UpsertRestaurantRequest request,
        Stream? imageStream,
        string? imageFileName,
        CancellationToken cancellationToken = default)
    {
        await ValidateOrThrowAsync(_restaurantValidator, request, cancellationToken);
        await EnsureApprovedOwnerAsync(ownerId, cancellationToken);

        Guid? imageFileId = null;
        if (imageStream is not null && !string.IsNullOrWhiteSpace(imageFileName))
        {
            var stored = await _fileService.UploadPrivateFileAsync(
                ownerId, FileCategory.RestaurantPhoto, imageStream, imageFileName, cancellationToken);
            imageFileId = stored.Id;
        }

        var now = _clock.UtcNow;
        var entity = new Restaurant
        {
            Id = Guid.NewGuid(),
            OwnerUserId = ownerId,
            NameEn = request.NameEn.Trim(),
            NameAr = request.NameAr.Trim(),
            DescriptionEn = request.DescriptionEn?.Trim(),
            DescriptionAr = request.DescriptionAr?.Trim(),
            CityArea = request.CityArea.Trim(),
            AddressLine = request.AddressLine.Trim(),
            Location = CreatePoint(request.Latitude, request.Longitude),
            Phone = request.Phone?.Trim(),
            ImageFileId = imageFileId,
            ApprovalStatus = ApprovalStatus.Pending,
            IsActive = true,
            CreatedAtUtc = now,
            UpdatedAtUtc = now
        };

        _db.Restaurants.Add(entity);
        await _db.SaveChangesAsync(cancellationToken);
        return MapListItem(entity, null, 0);
    }

    public async Task<RestaurantListItemDto> UpdateOwnerRestaurantAsync(
        Guid ownerId,
        Guid restaurantId,
        UpsertRestaurantRequest request,
        CancellationToken cancellationToken = default)
    {
        await ValidateOrThrowAsync(_restaurantValidator, request, cancellationToken);
        await EnsureApprovedOwnerAsync(ownerId, cancellationToken);

        var entity = await _db.Restaurants.FirstOrDefaultAsync(r => r.Id == restaurantId, cancellationToken)
                     ?? throw DomainException.NotFound("restaurant-not-found", "Restaurant not found.");

        if (entity.OwnerUserId != ownerId)
        {
            throw DomainException.Forbidden("not-restaurant-owner", "You can only edit your own restaurants.");
        }

        entity.NameEn = request.NameEn.Trim();
        entity.NameAr = request.NameAr.Trim();
        entity.DescriptionEn = request.DescriptionEn?.Trim();
        entity.DescriptionAr = request.DescriptionAr?.Trim();
        entity.CityArea = request.CityArea.Trim();
        entity.AddressLine = request.AddressLine.Trim();
        entity.Location = CreatePoint(request.Latitude, request.Longitude);
        entity.Phone = request.Phone?.Trim();
        // Editing an approved restaurant requires admin re-approval.
        entity.ApprovalStatus = ApprovalStatus.Pending;
        entity.ApprovedByAdminId = null;
        entity.RejectionReason = null;
        entity.UpdatedAtUtc = _clock.UtcNow;

        await _db.SaveChangesAsync(cancellationToken);
        return MapListItem(entity, null, 0);
    }

    public async Task DeactivateOwnerRestaurantAsync(Guid ownerId, Guid restaurantId, CancellationToken cancellationToken = default)
    {
        await EnsureApprovedOwnerAsync(ownerId, cancellationToken);
        var entity = await _db.Restaurants.FirstOrDefaultAsync(r => r.Id == restaurantId, cancellationToken)
                     ?? throw DomainException.NotFound("restaurant-not-found", "Restaurant not found.");

        if (entity.OwnerUserId != ownerId)
        {
            throw DomainException.Forbidden("not-restaurant-owner", "You can only deactivate your own restaurants.");
        }

        entity.IsActive = false;
        entity.UpdatedAtUtc = _clock.UtcNow;
        await _db.SaveChangesAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<RestaurantOfferDto>> GetOwnerOffersAsync(Guid ownerId, CancellationToken cancellationToken = default)
    {
        await EnsureApprovedOwnerAsync(ownerId, cancellationToken);
        var myRestaurants = await _db.Restaurants.AsNoTracking()
            .Where(r => r.OwnerUserId == ownerId)
            .Select(r => new { r.Id, r.NameEn, r.NameAr })
            .ToDictionaryAsync(r => r.Id, cancellationToken);

        if (myRestaurants.Count == 0) return [];

        var offers = await _db.RestaurantOffers.AsNoTracking()
            .Where(o => myRestaurants.Keys.Contains(o.RestaurantId))
            .OrderByDescending(o => o.CreatedAtUtc)
            .ToListAsync(cancellationToken);

        return offers.Select(o =>
        {
            var r = myRestaurants[o.RestaurantId];
            return MapOffer(o, r.NameEn, r.NameAr);
        }).ToList();
    }

    public async Task<RestaurantOfferDto> CreateOwnerOfferAsync(
        Guid ownerId,
        UpsertOfferRequest request,
        CancellationToken cancellationToken = default)
    {
        await ValidateOrThrowAsync(_offerValidator, request, cancellationToken);
        await EnsureApprovedOwnerAsync(ownerId, cancellationToken);

        var restaurant = await _db.Restaurants.AsNoTracking()
            .FirstOrDefaultAsync(r => r.Id == request.RestaurantId, cancellationToken)
            ?? throw DomainException.NotFound("restaurant-not-found", "Restaurant not found.");

        if (restaurant.OwnerUserId != ownerId)
        {
            throw DomainException.Forbidden("not-restaurant-owner", "You can only create offers for your own restaurants.");
        }

        var now = _clock.UtcNow;
        var offer = new RestaurantOffer
        {
            Id = Guid.NewGuid(),
            RestaurantId = restaurant.Id,
            TitleEn = request.TitleEn.Trim(),
            TitleAr = request.TitleAr.Trim(),
            DescriptionEn = request.DescriptionEn?.Trim(),
            DescriptionAr = request.DescriptionAr?.Trim(),
            DiscountLabel = request.DiscountLabel?.Trim(),
            StartsAtUtc = DateTime.SpecifyKind(request.StartsAtUtc, DateTimeKind.Utc),
            EndsAtUtc = DateTime.SpecifyKind(request.EndsAtUtc, DateTimeKind.Utc),
            ApprovalStatus = ApprovalStatus.Pending,
            IsActive = true,
            CreatedAtUtc = now,
            UpdatedAtUtc = now
        };

        _db.RestaurantOffers.Add(offer);
        await _db.SaveChangesAsync(cancellationToken);
        return MapOffer(offer, restaurant.NameEn, restaurant.NameAr);
    }

    public async Task DeactivateOwnerOfferAsync(Guid ownerId, Guid offerId, CancellationToken cancellationToken = default)
    {
        await EnsureApprovedOwnerAsync(ownerId, cancellationToken);
        var offer = await _db.RestaurantOffers.FirstOrDefaultAsync(o => o.Id == offerId, cancellationToken)
                    ?? throw DomainException.NotFound("offer-not-found", "Offer not found.");

        var ownsRestaurant = await _db.Restaurants.AsNoTracking()
            .AnyAsync(r => r.Id == offer.RestaurantId && r.OwnerUserId == ownerId, cancellationToken);

        if (!ownsRestaurant)
        {
            throw DomainException.Forbidden("not-restaurant-owner", "You can only manage offers for your own restaurants.");
        }

        offer.IsActive = false;
        offer.UpdatedAtUtc = _clock.UtcNow;
        await _db.SaveChangesAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<RestaurantListItemDto>> GetAllRestaurantsForAdminAsync(CancellationToken cancellationToken = default)
    {
        var list = await _db.Restaurants.AsNoTracking()
            .OrderByDescending(r => r.UpdatedAtUtc)
            .Take(100)
            .ToListAsync(cancellationToken);

        return list.Select(r => MapListItem(r, null, 0)).ToList();
    }

    public async Task<RestaurantListItemDto> CreateAdminRestaurantAsync(
        Guid adminId,
        UpsertRestaurantRequest request,
        string? ipAddress,
        CancellationToken cancellationToken = default)
    {
        await ValidateOrThrowAsync(_restaurantValidator, request, cancellationToken);

        var now = _clock.UtcNow;
        var entity = new Restaurant
        {
            Id = Guid.NewGuid(),
            OwnerUserId = null,
            NameEn = request.NameEn.Trim(),
            NameAr = request.NameAr.Trim(),
            DescriptionEn = request.DescriptionEn?.Trim(),
            DescriptionAr = request.DescriptionAr?.Trim(),
            CityArea = request.CityArea.Trim(),
            AddressLine = request.AddressLine.Trim(),
            Location = CreatePoint(request.Latitude, request.Longitude),
            Phone = request.Phone?.Trim(),
            ApprovalStatus = ApprovalStatus.Approved,
            ApprovedByAdminId = adminId,
            IsActive = true,
            CreatedAtUtc = now,
            UpdatedAtUtc = now
        };

        _db.Restaurants.Add(entity);
        _audit.Stage(adminId, "AdminCreateRestaurant", "Restaurant", entity.Id.ToString(), new { entity.NameEn, entity.CityArea }, ipAddress);
        await _db.SaveChangesAsync(cancellationToken);
        return MapListItem(entity, null, 0);
    }

    public async Task ApproveRestaurantAsync(Guid adminId, Guid restaurantId, string? ipAddress, CancellationToken cancellationToken = default)
    {
        var r = await _db.Restaurants.FirstOrDefaultAsync(x => x.Id == restaurantId, cancellationToken)
                ?? throw DomainException.NotFound("restaurant-not-found", "Restaurant not found.");

        r.ApprovalStatus = ApprovalStatus.Approved;
        r.RejectionReason = null;
        r.ApprovedByAdminId = adminId;
        r.UpdatedAtUtc = _clock.UtcNow;

        _audit.Stage(adminId, "ApproveRestaurant", "Restaurant", r.Id.ToString(), null, ipAddress);
        await _db.SaveChangesAsync(cancellationToken);
    }

    public async Task RejectRestaurantAsync(Guid adminId, Guid restaurantId, string reason, string? ipAddress, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(reason)) throw DomainException.BadRequest("reason-required", "Reason is required.");

        var r = await _db.Restaurants.FirstOrDefaultAsync(x => x.Id == restaurantId, cancellationToken)
                ?? throw DomainException.NotFound("restaurant-not-found", "Restaurant not found.");

        r.ApprovalStatus = ApprovalStatus.Rejected;
        r.RejectionReason = reason.Trim();
        r.ApprovedByAdminId = adminId;
        r.UpdatedAtUtc = _clock.UtcNow;

        _audit.Stage(adminId, "RejectRestaurant", "Restaurant", r.Id.ToString(), new { reason = r.RejectionReason }, ipAddress);
        await _db.SaveChangesAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<RestaurantOfferDto>> GetAllOffersForAdminAsync(CancellationToken cancellationToken = default)
    {
        var offers = await _db.RestaurantOffers.AsNoTracking()
            .OrderByDescending(o => o.CreatedAtUtc)
            .Take(100)
            .ToListAsync(cancellationToken);

        var ids = offers.Select(o => o.RestaurantId).Distinct().ToList();
        var restaurants = await _db.Restaurants.AsNoTracking()
            .Where(r => ids.Contains(r.Id))
            .Select(r => new { r.Id, r.NameEn, r.NameAr })
            .ToDictionaryAsync(r => r.Id, cancellationToken);

        return offers.Select(o =>
        {
            restaurants.TryGetValue(o.RestaurantId, out var r);
            return MapOffer(o, r?.NameEn ?? string.Empty, r?.NameAr ?? string.Empty);
        }).ToList();
    }

    public async Task<RestaurantOfferDto> CreateAdminOfferAsync(
        Guid adminId,
        UpsertOfferRequest request,
        string? ipAddress,
        CancellationToken cancellationToken = default)
    {
        await ValidateOrThrowAsync(_offerValidator, request, cancellationToken);

        var restaurant = await _db.Restaurants.AsNoTracking()
            .FirstOrDefaultAsync(r => r.Id == request.RestaurantId, cancellationToken)
            ?? throw DomainException.NotFound("restaurant-not-found", "Restaurant not found.");

        var now = _clock.UtcNow;
        var offer = new RestaurantOffer
        {
            Id = Guid.NewGuid(),
            RestaurantId = restaurant.Id,
            TitleEn = request.TitleEn.Trim(),
            TitleAr = request.TitleAr.Trim(),
            DescriptionEn = request.DescriptionEn?.Trim(),
            DescriptionAr = request.DescriptionAr?.Trim(),
            DiscountLabel = request.DiscountLabel?.Trim(),
            StartsAtUtc = DateTime.SpecifyKind(request.StartsAtUtc, DateTimeKind.Utc),
            EndsAtUtc = DateTime.SpecifyKind(request.EndsAtUtc, DateTimeKind.Utc),
            ApprovalStatus = ApprovalStatus.Approved,
            ApprovedByAdminId = adminId,
            IsActive = true,
            CreatedAtUtc = now,
            UpdatedAtUtc = now
        };

        _db.RestaurantOffers.Add(offer);
        _audit.Stage(adminId, "AdminCreateOffer", "RestaurantOffer", offer.Id.ToString(), new { offer.TitleEn }, ipAddress);
        await _db.SaveChangesAsync(cancellationToken);
        return MapOffer(offer, restaurant.NameEn, restaurant.NameAr);
    }

    public async Task ApproveOfferAsync(Guid adminId, Guid offerId, string? ipAddress, CancellationToken cancellationToken = default)
    {
        var offer = await _db.RestaurantOffers.FirstOrDefaultAsync(o => o.Id == offerId, cancellationToken)
                    ?? throw DomainException.NotFound("offer-not-found", "Offer not found.");

        offer.ApprovalStatus = ApprovalStatus.Approved;
        offer.RejectionReason = null;
        offer.ApprovedByAdminId = adminId;
        offer.UpdatedAtUtc = _clock.UtcNow;

        _audit.Stage(adminId, "ApproveOffer", "RestaurantOffer", offer.Id.ToString(), null, ipAddress);
        await _db.SaveChangesAsync(cancellationToken);
    }

    public async Task RejectOfferAsync(Guid adminId, Guid offerId, string reason, string? ipAddress, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(reason)) throw DomainException.BadRequest("reason-required", "Reason is required.");

        var offer = await _db.RestaurantOffers.FirstOrDefaultAsync(o => o.Id == offerId, cancellationToken)
                    ?? throw DomainException.NotFound("offer-not-found", "Offer not found.");

        offer.ApprovalStatus = ApprovalStatus.Rejected;
        offer.RejectionReason = reason.Trim();
        offer.ApprovedByAdminId = adminId;
        offer.UpdatedAtUtc = _clock.UtcNow;

        _audit.Stage(adminId, "RejectOffer", "RestaurantOffer", offer.Id.ToString(), new { reason = offer.RejectionReason }, ipAddress);
        await _db.SaveChangesAsync(cancellationToken);
    }

    private async Task EnsureApprovedOwnerAsync(Guid ownerId, CancellationToken cancellationToken)
    {
        var approved = await _db.RestaurantOwnerProfiles.AsNoTracking()
            .AnyAsync(o => o.UserId == ownerId && o.ApprovalStatus == ApprovalStatus.Approved, cancellationToken);

        if (!approved)
        {
            throw DomainException.Forbidden("owner-not-approved", "Only approved restaurant owners can manage restaurants or offers.");
        }
    }

    /// <summary>
    /// Critical WGS84 coordinate order: X = Longitude, Y = Latitude (SRID 4326).
    /// </summary>
    private static Point CreatePoint(double latitude, double longitude) =>
        new(longitude, latitude) { SRID = 4326 };

    private static RestaurantListItemDto MapListItem(
        Restaurant r,
        double? distanceMeters,
        int activeOffers,
        IReadOnlyList<RestaurantMenuItemDto>? menuItems = null) =>
        new(
            r.Id,
            r.NameEn,
            r.NameAr,
            r.CityArea,
            r.AddressLine,
            r.Location.Y,
            r.Location.X,
            distanceMeters,
            r.Phone,
            r.ImageFileId.HasValue ? $"/api/v1/files/{r.ImageFileId.Value}" : null,
            r.ApprovalStatus.ToString(),
            r.IsActive,
            activeOffers,
            menuItems);

    private static RestaurantMenuItemDto MapMenuItem(RestaurantMenuItem m) =>
        new(m.Id, m.NameEn, m.NameAr, m.Calories, m.ProteinG, m.CarbsG, m.FatG, m.PriceEgp);

    private static RestaurantOfferDto MapOffer(RestaurantOffer o, string restEn, string restAr) =>
        new(
            o.Id,
            o.RestaurantId,
            restEn,
            restAr,
            o.TitleEn,
            o.TitleAr,
            o.DescriptionEn,
            o.DescriptionAr,
            o.DiscountLabel,
            o.StartsAtUtc,
            o.EndsAtUtc,
            o.ApprovalStatus.ToString(),
            o.IsActive);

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
