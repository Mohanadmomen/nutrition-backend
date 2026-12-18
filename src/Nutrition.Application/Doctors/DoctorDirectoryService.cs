using Microsoft.EntityFrameworkCore;
using Nutrition.Application.Common.Interfaces;
using Nutrition.Application.Common.Models;
using Nutrition.Domain.Entities;
using Nutrition.Domain.Enums;
using Nutrition.Domain.Exceptions;

namespace Nutrition.Application.Doctors;

public interface IDoctorDirectoryService
{
    Task<PagedResult<DoctorListItemDto>> BrowseDoctorsAsync(
        DoctorDirectoryQuery query,
        CancellationToken cancellationToken = default);

    Task<DoctorDetailDto> GetDoctorDetailAsync(
        Guid doctorId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<DoctorSlotDto>> GetAvailableSlotsAsync(
        Guid doctorId,
        DateTime? fromUtc,
        DateTime? toUtc,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Guid>> GetFavoriteDoctorIdsAsync(
        Guid patientId,
        CancellationToken cancellationToken = default);

    Task<bool> ToggleFavoriteDoctorAsync(
        Guid patientId,
        Guid doctorId,
        CancellationToken cancellationToken = default);
}

public sealed class DoctorDirectoryService : IDoctorDirectoryService
{
    private readonly IAppDbContext _db;
    private readonly IIdentityAuthStore _identityStore;
    private readonly IClock _clock;

    public DoctorDirectoryService(IAppDbContext db, IIdentityAuthStore identityStore, IClock clock)
    {
        _db = db;
        _identityStore = identityStore;
        _clock = clock;
    }

    public async Task<PagedResult<DoctorListItemDto>> BrowseDoctorsAsync(
        DoctorDirectoryQuery query,
        CancellationToken cancellationToken = default)
    {
        var (page, pageSize) = PagedResult<DoctorListItemDto>.Normalize(query.Page, query.PageSize);

        var profilesQuery = _db.DoctorProfiles
            .AsNoTracking()
            .Where(d => d.ApprovalStatus == ApprovalStatus.Approved);

        if (!string.IsNullOrWhiteSpace(query.Specialty))
        {
            var specialty = query.Specialty.Trim();
            profilesQuery = profilesQuery.Where(d => d.Specialty.Contains(specialty));
        }

        if (query.MinRating.HasValue)
        {
            profilesQuery = profilesQuery.Where(d => d.AverageRating >= query.MinRating.Value);
        }

        if (query.MaxPrice.HasValue)
        {
            profilesQuery = profilesQuery.Where(d => d.SessionPriceEgp <= query.MaxPrice.Value);
        }

        var approvedProfiles = await profilesQuery
            .OrderByDescending(d => d.AverageRating)
            .ThenBy(d => d.SessionPriceEgp)
            .ToListAsync(cancellationToken);

        if (approvedProfiles.Count == 0)
        {
            return new PagedResult<DoctorListItemDto>([], page, pageSize, 0, false);
        }

        var activeUsers = await _identityStore.GetActiveUsersByIdsAsync(
            approvedProfiles.Select(p => p.UserId),
            cancellationToken);

        var search = query.Search?.Trim();
        var filtered = approvedProfiles
            .Where(p => activeUsers.ContainsKey(p.UserId))
            .Select(p =>
            {
                var user = activeUsers[p.UserId];
                return new DoctorListItemDto(
                    p.UserId,
                    user.FullName,
                    p.Specialty,
                    p.SessionPriceEgp,
                    p.SessionDurationMinutes,
                    p.AverageRating,
                    p.ReviewCount,
                    p.AvatarFileId.HasValue ? $"/api/v1/files/{p.AvatarFileId.Value}" : null);
            });

        if (!string.IsNullOrWhiteSpace(search))
        {
            filtered = filtered.Where(item =>
                item.FullName.Contains(search, StringComparison.OrdinalIgnoreCase)
                || item.Specialty.Contains(search, StringComparison.OrdinalIgnoreCase));
        }

        var allMatches = filtered.ToList();
        var totalCount = allMatches.Count;
        var pageItems = allMatches
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToList();

        return new PagedResult<DoctorListItemDto>(
            pageItems,
            page,
            pageSize,
            totalCount,
            page * pageSize < totalCount);
    }

    public async Task<DoctorDetailDto> GetDoctorDetailAsync(
        Guid doctorId,
        CancellationToken cancellationToken = default)
    {
        var profile = await _db.DoctorProfiles
            .AsNoTracking()
            .FirstOrDefaultAsync(
                d => d.UserId == doctorId && d.ApprovalStatus == ApprovalStatus.Approved,
                cancellationToken);

        if (profile is null)
        {
            throw DomainException.NotFound("doctor-not-found", "Doctor profile was not found.");
        }

        var user = await _identityStore.FindByIdAsync(doctorId, cancellationToken);
        if (user is null || !user.IsActive || user.IsDeleted)
        {
            throw DomainException.NotFound("doctor-not-found", "Doctor profile was not found.");
        }

        return new DoctorDetailDto(
            profile.UserId,
            user.FullName,
            profile.Specialty,
            profile.Bio,
            profile.SessionPriceEgp,
            profile.SessionDurationMinutes,
            profile.AverageRating,
            profile.ReviewCount,
            profile.AvatarFileId.HasValue ? $"/api/v1/files/{profile.AvatarFileId.Value}" : null);
    }

    public async Task<IReadOnlyList<DoctorSlotDto>> GetAvailableSlotsAsync(
        Guid doctorId,
        DateTime? fromUtc,
        DateTime? toUtc,
        CancellationToken cancellationToken = default)
    {
        var isApproved = await _db.DoctorProfiles
            .AsNoTracking()
            .AnyAsync(d => d.UserId == doctorId && d.ApprovalStatus == ApprovalStatus.Approved, cancellationToken);

        if (!isApproved)
        {
            throw DomainException.NotFound("doctor-not-found", "Doctor profile was not found.");
        }

        var now = _clock.UtcNow;
        var effectiveFrom = fromUtc.HasValue && fromUtc.Value > now ? fromUtc.Value : now;
        var effectiveTo = toUtc ?? effectiveFrom.AddDays(30);

        var activeBookedSlotIds = await _db.Bookings
            .AsNoTracking()
            .Where(b => b.DoctorId == doctorId
                        && (b.Status == BookingStatus.AwaitingReview
                            || b.Status == BookingStatus.Confirmed
                            || b.Status == BookingStatus.Completed
                            || (b.Status == BookingStatus.Held
                                && b.HoldExpiresAtUtc != null
                                && b.HoldExpiresAtUtc > now)))
            .Select(b => b.DoctorAvailabilitySlotId)
            .ToListAsync(cancellationToken);

        return await _db.DoctorAvailabilitySlots
            .AsNoTracking()
            .Where(s => s.DoctorId == doctorId
                        && !s.IsCancelledByDoctor
                        && s.StartAtUtc >= effectiveFrom
                        && s.StartAtUtc <= effectiveTo
                        && !activeBookedSlotIds.Contains(s.Id))
            .OrderBy(s => s.StartAtUtc)
            .Select(s => new DoctorSlotDto(
                s.Id,
                s.DoctorId,
                s.StartAtUtc,
                s.EndAtUtc,
                s.IsCancelledByDoctor))
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<Guid>> GetFavoriteDoctorIdsAsync(
        Guid patientId,
        CancellationToken cancellationToken = default)
    {
        return await _db.PatientFavoriteDoctors
            .AsNoTracking()
            .Where(f => f.PatientId == patientId)
            .OrderByDescending(f => f.CreatedAtUtc)
            .Select(f => f.DoctorId)
            .ToListAsync(cancellationToken);
    }

    public async Task<bool> ToggleFavoriteDoctorAsync(
        Guid patientId,
        Guid doctorId,
        CancellationToken cancellationToken = default)
    {
        var existing = await _db.PatientFavoriteDoctors
            .FirstOrDefaultAsync(f => f.PatientId == patientId && f.DoctorId == doctorId, cancellationToken);

        if (existing is not null)
        {
            _db.PatientFavoriteDoctors.Remove(existing);
            await _db.SaveChangesAsync(cancellationToken);
            return false;
        }

        var doctorExists = await _db.DoctorProfiles
            .AsNoTracking()
            .AnyAsync(d => d.UserId == doctorId && d.ApprovalStatus == ApprovalStatus.Approved, cancellationToken);
        if (!doctorExists)
        {
            throw DomainException.NotFound("doctor-not-found", "Doctor profile was not found.");
        }

        _db.PatientFavoriteDoctors.Add(new PatientFavoriteDoctor
        {
            PatientId = patientId,
            DoctorId = doctorId,
            CreatedAtUtc = _clock.UtcNow
        });
        await _db.SaveChangesAsync(cancellationToken);
        return true;
    }
}
