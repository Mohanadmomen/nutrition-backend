namespace Nutrition.Application.Common.Interfaces;

public sealed record IdentityUserRecord(
    Guid Id,
    string FullName,
    string Email,
    string Role,
    string PreferredLocale,
    string? CityArea,
    bool IsActive,
    bool IsDeleted,
    string? ApprovalStatus,
    string? RejectionReason,
    string? PhoneNumber = null);

public sealed record PublicUserBasicInfo(Guid Id, string FullName, string? CityArea);

public sealed record CreateUserResult(bool Succeeded, IdentityUserRecord? User, string[] Errors);

public interface IIdentityAuthStore
{
    Task<IdentityUserRecord?> FindByIdAsync(Guid userId, CancellationToken cancellationToken = default);
    Task<IdentityUserRecord?> FindByEmailAsync(string email, CancellationToken cancellationToken = default);
    Task<bool> CheckPasswordAsync(Guid userId, string password, CancellationToken cancellationToken = default);

    Task<CreateUserResult> CreatePatientAsync(
        string fullName,
        string email,
        string password,
        string preferredLocale,
        string? cityArea,
        DateTime createdAtUtc,
        CancellationToken cancellationToken = default);

    Task<CreateUserResult> CreateDoctorUserAsync(
        string fullName,
        string email,
        string password,
        string preferredLocale,
        string? cityArea,
        DateTime createdAtUtc,
        CancellationToken cancellationToken = default);

    Task<Dictionary<Guid, PublicUserBasicInfo>> GetActiveUsersByIdsAsync(
        IEnumerable<Guid> userIds,
        CancellationToken cancellationToken = default);

    Task<Dictionary<Guid, PublicUserBasicInfo>> GetAllUsersByIdsAsync(
        IEnumerable<Guid> userIds,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<IdentityUserRecord>> SearchUsersAsync(
        string? search,
        CancellationToken cancellationToken = default);

    Task<CreateUserResult> CreateRestaurantOwnerUserAsync(
        string fullName,
        string email,
        string password,
        string preferredLocale,
        DateTime createdAtUtc,
        CancellationToken cancellationToken = default);

    Task SetUserActiveStatusAsync(
        Guid userId,
        bool isActive,
        CancellationToken cancellationToken = default);

    Task<IdentityUserRecord> UpdatePreferencesAsync(
        Guid userId,
        string fullName,
        string preferredLocale,
        string? cityArea,
        string? email = null,
        string? phoneNumber = null,
        CancellationToken cancellationToken = default);

    Task AnonymizeAndDeleteAccountAsync(
        Guid userId,
        DateTime deletedAtUtc,
        CancellationToken cancellationToken = default);
}
