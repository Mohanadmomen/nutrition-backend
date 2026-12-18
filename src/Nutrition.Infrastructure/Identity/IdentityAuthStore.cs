using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Nutrition.Application.Common.Interfaces;
using Nutrition.Domain.Enums;
using Nutrition.Domain.Exceptions;
using Nutrition.Infrastructure.Persistence;

namespace Nutrition.Infrastructure.Identity;

public sealed class IdentityAuthStore : IIdentityAuthStore
{
    private readonly UserManager<AppUser> _userManager;
    private readonly AppDbContext _db;

    public IdentityAuthStore(UserManager<AppUser> userManager, AppDbContext db)
    {
        _userManager = userManager;
        _db = db;
    }

    public async Task<IdentityUserRecord?> FindByIdAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var user = await _db.Users
            .AsNoTracking()
            .FirstOrDefaultAsync(u => u.Id == userId, cancellationToken);

        return user is null ? null : await MapAsync(user);
    }

    public async Task<IdentityUserRecord?> FindByEmailAsync(string email, CancellationToken cancellationToken = default)
    {
        var normalized = _userManager.NormalizeEmail(email);
        var user = await _db.Users
            .AsNoTracking()
            .FirstOrDefaultAsync(u => u.NormalizedEmail == normalized, cancellationToken);

        return user is null ? null : await MapAsync(user);
    }

    public async Task<bool> CheckPasswordAsync(Guid userId, string password, CancellationToken cancellationToken = default)
    {
        var user = await _userManager.FindByIdAsync(userId.ToString());
        if (user is null)
        {
            return false;
        }

        return await _userManager.CheckPasswordAsync(user, password);
    }

    public async Task<CreateUserResult> CreatePatientAsync(
        string fullName,
        string email,
        string password,
        string preferredLocale,
        string? cityArea,
        DateTime createdAtUtc,
        CancellationToken cancellationToken = default)
    {
        var user = new AppUser
        {
            Id = Guid.NewGuid(),
            UserName = email,
            Email = email,
            FullName = fullName,
            PreferredLocale = preferredLocale,
            CityArea = cityArea,
            IsActive = true,
            IsDeleted = false,
            CreatedAtUtc = createdAtUtc
        };

        var createResult = await _userManager.CreateAsync(user, password);
        if (!createResult.Succeeded)
        {
            return new CreateUserResult(false, null, createResult.Errors.Select(e => e.Description).ToArray());
        }

        var roleResult = await _userManager.AddToRoleAsync(user, UserRoles.Patient);
        if (!roleResult.Succeeded)
        {
            return new CreateUserResult(false, null, roleResult.Errors.Select(e => e.Description).ToArray());
        }

        var record = new IdentityUserRecord(
            user.Id,
            user.FullName,
            user.Email!,
            UserRoles.Patient,
            user.PreferredLocale,
            user.CityArea,
            user.IsActive,
            user.IsDeleted,
            null,
            null);

        return new CreateUserResult(true, record, []);
    }

    public async Task<CreateUserResult> CreateDoctorUserAsync(
        string fullName,
        string email,
        string password,
        string preferredLocale,
        string? cityArea,
        DateTime createdAtUtc,
        CancellationToken cancellationToken = default)
    {
        var user = new AppUser
        {
            Id = Guid.NewGuid(),
            UserName = email,
            Email = email,
            FullName = fullName,
            PreferredLocale = preferredLocale,
            CityArea = cityArea,
            IsActive = true,
            IsDeleted = false,
            CreatedAtUtc = createdAtUtc
        };

        var createResult = await _userManager.CreateAsync(user, password);
        if (!createResult.Succeeded)
        {
            return new CreateUserResult(false, null, createResult.Errors.Select(e => e.Description).ToArray());
        }

        var roleResult = await _userManager.AddToRoleAsync(user, UserRoles.Doctor);
        if (!roleResult.Succeeded)
        {
            return new CreateUserResult(false, null, roleResult.Errors.Select(e => e.Description).ToArray());
        }

        var record = new IdentityUserRecord(
            user.Id,
            user.FullName,
            user.Email!,
            UserRoles.Doctor,
            user.PreferredLocale,
            user.CityArea,
            user.IsActive,
            user.IsDeleted,
            "Pending",
            null);

        return new CreateUserResult(true, record, []);
    }

    public async Task<Dictionary<Guid, PublicUserBasicInfo>> GetActiveUsersByIdsAsync(
        IEnumerable<Guid> userIds,
        CancellationToken cancellationToken = default)
    {
        var idList = userIds.Distinct().ToList();
        if (idList.Count == 0)
        {
            return new Dictionary<Guid, PublicUserBasicInfo>();
        }

        return await _db.Users
            .AsNoTracking()
            .Where(u => idList.Contains(u.Id) && u.IsActive && !u.IsDeleted)
            .Select(u => new PublicUserBasicInfo(u.Id, u.FullName, u.CityArea))
            .ToDictionaryAsync(u => u.Id, cancellationToken);
    }

    public async Task<Dictionary<Guid, PublicUserBasicInfo>> GetAllUsersByIdsAsync(
        IEnumerable<Guid> userIds,
        CancellationToken cancellationToken = default)
    {
        var idList = userIds.Distinct().ToList();
        if (idList.Count == 0)
        {
            return new Dictionary<Guid, PublicUserBasicInfo>();
        }

        return await _db.Users
            .AsNoTracking()
            .Where(u => idList.Contains(u.Id))
            .Select(u => new PublicUserBasicInfo(u.Id, u.FullName, u.CityArea))
            .ToDictionaryAsync(u => u.Id, cancellationToken);
    }

    public async Task<IReadOnlyList<IdentityUserRecord>> SearchUsersAsync(
        string? search,
        CancellationToken cancellationToken = default)
    {
        var query = _db.Users.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(u => u.FullName.Contains(term) || (u.Email != null && u.Email.Contains(term)));
        }

        var users = await query
            .OrderByDescending(u => u.CreatedAtUtc)
            .Take(100)
            .ToListAsync(cancellationToken);

        var result = new List<IdentityUserRecord>(users.Count);
        foreach (var user in users)
        {
            result.Add(await MapAsync(user));
        }

        return result;
    }

    public async Task<CreateUserResult> CreateRestaurantOwnerUserAsync(
        string fullName,
        string email,
        string password,
        string preferredLocale,
        DateTime createdAtUtc,
        CancellationToken cancellationToken = default)
    {
        var user = new AppUser
        {
            Id = Guid.NewGuid(),
            UserName = email,
            Email = email,
            FullName = fullName,
            PreferredLocale = preferredLocale,
            IsActive = true,
            IsDeleted = false,
            CreatedAtUtc = createdAtUtc
        };

        var createResult = await _userManager.CreateAsync(user, password);
        if (!createResult.Succeeded)
        {
            return new CreateUserResult(false, null, createResult.Errors.Select(e => e.Description).ToArray());
        }

        var roleResult = await _userManager.AddToRoleAsync(user, UserRoles.RestaurantOwner);
        if (!roleResult.Succeeded)
        {
            return new CreateUserResult(false, null, roleResult.Errors.Select(e => e.Description).ToArray());
        }

        var record = new IdentityUserRecord(
            user.Id,
            user.FullName,
            user.Email!,
            UserRoles.RestaurantOwner,
            user.PreferredLocale,
            user.CityArea,
            user.IsActive,
            user.IsDeleted,
            "Pending",
            null);

        return new CreateUserResult(true, record, []);
    }

    public async Task SetUserActiveStatusAsync(
        Guid userId,
        bool isActive,
        CancellationToken cancellationToken = default)
    {
        var user = await _db.Users.FirstOrDefaultAsync(u => u.Id == userId, cancellationToken)
                   ?? throw DomainException.NotFound("user-not-found", "User not found.");

        if (user.IsDeleted)
        {
            throw DomainException.Conflict("user-deleted", "Deleted accounts cannot be modified.");
        }

        user.IsActive = isActive;
        user.SecurityStamp = Guid.NewGuid().ToString("N");
        await _db.SaveChangesAsync(cancellationToken);
    }

    public async Task<IdentityUserRecord> UpdatePreferencesAsync(
        Guid userId,
        string fullName,
        string preferredLocale,
        string? cityArea,
        string? email = null,
        string? phoneNumber = null,
        CancellationToken cancellationToken = default)
    {
        var user = await _db.Users.FirstOrDefaultAsync(u => u.Id == userId, cancellationToken);
        if (user is null || user.IsDeleted || !user.IsActive)
        {
            throw DomainException.Unauthorized("account-unavailable", "Account is not active.");
        }

        if (!string.IsNullOrWhiteSpace(email))
        {
            var trimmedEmail = email.Trim();
            var normalizedEmail = _userManager.NormalizeEmail(trimmedEmail);
            if (!string.Equals(user.NormalizedEmail, normalizedEmail, StringComparison.Ordinal))
            {
                var taken = await _db.Users
                    .AsNoTracking()
                    .AnyAsync(u => u.Id != userId && u.NormalizedEmail == normalizedEmail, cancellationToken);
                if (taken)
                {
                    throw DomainException.Conflict(
                        "email-already-in-use",
                        "This email address is already registered to another account.");
                }

                user.Email = trimmedEmail;
                user.NormalizedEmail = normalizedEmail;
                user.UserName = trimmedEmail;
                user.NormalizedUserName = _userManager.NormalizeName(trimmedEmail);
            }
        }

        user.FullName = fullName;
        user.PreferredLocale = preferredLocale;
        user.CityArea = cityArea;
        user.PhoneNumber = string.IsNullOrWhiteSpace(phoneNumber) ? null : phoneNumber.Trim();

        await _db.SaveChangesAsync(cancellationToken);
        return await MapAsync(user);
    }

    public async Task AnonymizeAndDeleteAccountAsync(
        Guid userId,
        DateTime deletedAtUtc,
        CancellationToken cancellationToken = default)
    {
        var user = await _db.Users.FirstOrDefaultAsync(u => u.Id == userId, cancellationToken);
        if (user is null || user.IsDeleted)
        {
            throw DomainException.NotFound("user-not-found", "User account not found.");
        }

        var anonymizedEmail = $"deleted-{user.Id:N}@anonymized.local";

        // Hard-delete private health tracking logs, push tokens, and notifications.
        var weights = await _db.WeightLogs.Where(x => x.PatientId == userId).ToListAsync(cancellationToken);
        var waterGoals = await _db.WaterGoals.Where(x => x.PatientId == userId).ToListAsync(cancellationToken);
        var waters = await _db.WaterLogs.Where(x => x.PatientId == userId).ToListAsync(cancellationToken);
        var meals = await _db.MealLogs.Where(x => x.PatientId == userId).ToListAsync(cancellationToken);
        var pushTokens = await _db.DevicePushTokens.Where(x => x.UserId == userId).ToListAsync(cancellationToken);
        var notifications = await _db.NotificationLogs.Where(x => x.UserId == userId).ToListAsync(cancellationToken);

        _db.WeightLogs.RemoveRange(weights);
        _db.WaterGoals.RemoveRange(waterGoals);
        _db.WaterLogs.RemoveRange(waters);
        _db.MealLogs.RemoveRange(meals);
        _db.DevicePushTokens.RemoveRange(pushTokens);
        _db.NotificationLogs.RemoveRange(notifications);

        user.IsDeleted = true;
        user.IsActive = false;
        user.DeletedAtUtc = deletedAtUtc;
        user.PasswordHash = null;
        user.SecurityStamp = Guid.NewGuid().ToString("N");
        user.ConcurrencyStamp = Guid.NewGuid().ToString("N");
        user.FullName = "Deleted User";
        user.Email = anonymizedEmail;
        user.NormalizedEmail = _userManager.NormalizeEmail(anonymizedEmail);
        user.UserName = anonymizedEmail;
        user.NormalizedUserName = _userManager.NormalizeName(anonymizedEmail);
        user.PhoneNumber = null;
        user.CityArea = null;

        await _db.SaveChangesAsync(cancellationToken);
    }

    private async Task<IdentityUserRecord> MapAsync(AppUser user)
    {
        var roles = await _userManager.GetRolesAsync(user);
        var role = roles.FirstOrDefault() ?? UserRoles.Patient;

        string? approvalStatus = null;
        string? rejectionReason = null;

        if (string.Equals(role, UserRoles.Doctor, StringComparison.OrdinalIgnoreCase))
        {
            var doctor = await _db.DoctorProfiles
                .AsNoTracking()
                .Where(d => d.UserId == user.Id)
                .Select(d => new { d.ApprovalStatus, d.RejectionReason })
                .FirstOrDefaultAsync();

            if (doctor is not null)
            {
                approvalStatus = doctor.ApprovalStatus.ToString();
                rejectionReason = doctor.RejectionReason;
            }
        }

        return new IdentityUserRecord(
            user.Id,
            user.FullName,
            user.Email ?? string.Empty,
            role,
            user.PreferredLocale,
            user.CityArea,
            user.IsActive,
            user.IsDeleted,
            approvalStatus,
            rejectionReason,
            user.PhoneNumber);
    }
}
