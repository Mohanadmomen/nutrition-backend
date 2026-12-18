using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Nutrition.Application.Common.Interfaces;
using Nutrition.Application.Common.Options;
using Nutrition.Application.Doctors;
using Nutrition.Application.Files;
using Nutrition.Domain.Entities;
using Nutrition.Domain.Enums;
using Nutrition.Domain.Exceptions;

namespace Nutrition.Application.Auth;

public interface IAuthService
{
    Task<AuthResponse> RegisterPatientAsync(RegisterPatientRequest request, string? clientIp, CancellationToken cancellationToken = default);
    Task<AuthResponse> RegisterDoctorAsync(RegisterDoctorRequest request, Stream licenseStream, string licenseFileName, string? clientIp, CancellationToken cancellationToken = default);
    Task<AuthResponse> LoginAsync(LoginRequest request, string? clientIp, CancellationToken cancellationToken = default);
    Task<AuthResponse> RefreshAsync(RefreshTokenRequest request, string? clientIp, CancellationToken cancellationToken = default);
    Task LogoutAsync(Guid userId, LogoutRequest request, CancellationToken cancellationToken = default);
    Task<UserSummaryDto> GetMeAsync(Guid userId, CancellationToken cancellationToken = default);
    Task<UserSummaryDto> UpdatePreferencesAsync(Guid userId, UpdatePreferencesRequest request, CancellationToken cancellationToken = default);
    Task DeleteAccountAsync(Guid userId, DeleteAccountRequest request, CancellationToken cancellationToken = default);
}

public sealed class AuthService : IAuthService
{
    private readonly IAppDbContext _db;
    private readonly IIdentityAuthStore _identityStore;
    private readonly ITokenService _tokenService;
    private readonly IClock _clock;
    private readonly JwtOptions _jwtOptions;
    private readonly IFileService _fileService;
    private readonly IValidator<RegisterPatientRequest> _registerValidator;
    private readonly IValidator<RegisterDoctorRequest> _registerDoctorValidator;
    private readonly IValidator<LoginRequest> _loginValidator;
    private readonly IValidator<RefreshTokenRequest> _refreshValidator;
    private readonly IValidator<UpdatePreferencesRequest> _preferencesValidator;
    private readonly IValidator<DeleteAccountRequest> _deleteAccountValidator;

    public AuthService(
        IAppDbContext db,
        IIdentityAuthStore identityStore,
        ITokenService tokenService,
        IClock clock,
        IOptions<JwtOptions> jwtOptions,
        IFileService fileService,
        IValidator<RegisterPatientRequest> registerValidator,
        IValidator<RegisterDoctorRequest> registerDoctorValidator,
        IValidator<LoginRequest> loginValidator,
        IValidator<RefreshTokenRequest> refreshValidator,
        IValidator<UpdatePreferencesRequest> preferencesValidator,
        IValidator<DeleteAccountRequest> deleteAccountValidator)
    {
        _db = db;
        _identityStore = identityStore;
        _tokenService = tokenService;
        _clock = clock;
        _jwtOptions = jwtOptions.Value;
        _fileService = fileService;
        _registerValidator = registerValidator;
        _registerDoctorValidator = registerDoctorValidator;
        _loginValidator = loginValidator;
        _refreshValidator = refreshValidator;
        _preferencesValidator = preferencesValidator;
        _deleteAccountValidator = deleteAccountValidator;
    }

    public async Task<AuthResponse> RegisterPatientAsync(
        RegisterPatientRequest request,
        string? clientIp,
        CancellationToken cancellationToken = default)
    {
        await ValidateOrThrowAsync(_registerValidator, request, cancellationToken);

        var normalizedEmail = request.Email.Trim();
        var existing = await _identityStore.FindByEmailAsync(normalizedEmail, cancellationToken);
        if (existing is not null)
        {
            throw DomainException.Conflict("email-already-exists", "An account with this email already exists.");
        }

        var locale = string.IsNullOrWhiteSpace(request.PreferredLocale) ? "ar" : request.PreferredLocale.Trim();
        var cityArea = string.IsNullOrWhiteSpace(request.CityArea) ? null : request.CityArea.Trim();

        var created = await _identityStore.CreatePatientAsync(
            request.FullName.Trim(),
            normalizedEmail,
            request.Password,
            locale,
            cityArea,
            _clock.UtcNow,
            cancellationToken);

        if (!created.Succeeded || created.User is null)
        {
            throw DomainException.BadRequest(
                "registration-failed",
                string.Join(" ", created.Errors));
        }

        return await IssueAuthResponseAsync(created.User, clientIp, cancellationToken);
    }

    public async Task<AuthResponse> RegisterDoctorAsync(
        RegisterDoctorRequest request,
        Stream licenseStream,
        string licenseFileName,
        string? clientIp,
        CancellationToken cancellationToken = default)
    {
        await ValidateOrThrowAsync(_registerDoctorValidator, request, cancellationToken);

        var normalizedEmail = request.Email.Trim();
        var existing = await _identityStore.FindByEmailAsync(normalizedEmail, cancellationToken);
        if (existing is not null)
        {
            throw DomainException.Conflict("email-already-exists", "An account with this email already exists.");
        }

        var locale = string.IsNullOrWhiteSpace(request.PreferredLocale) ? "ar" : request.PreferredLocale.Trim();
        var cityArea = string.IsNullOrWhiteSpace(request.CityArea) ? null : request.CityArea.Trim();
        var now = _clock.UtcNow;

        var created = await _identityStore.CreateDoctorUserAsync(
            request.FullName.Trim(),
            normalizedEmail,
            request.Password,
            locale,
            cityArea,
            now,
            cancellationToken);

        if (!created.Succeeded || created.User is null)
        {
            throw DomainException.BadRequest("registration-failed", string.Join(" ", created.Errors));
        }

        var licenseFile = await _fileService.UploadPrivateFileAsync(
            created.User.Id,
            FileCategory.DoctorLicense,
            licenseStream,
            licenseFileName,
            cancellationToken);

        var profile = new DoctorProfile
        {
            UserId = created.User.Id,
            Specialty = request.Specialty.Trim(),
            Bio = string.IsNullOrWhiteSpace(request.Bio) ? null : request.Bio.Trim(),
            SessionPriceEgp = request.SessionPriceEgp,
            SessionDurationMinutes = request.SessionDurationMinutes,
            LicenseNumber = request.LicenseNumber.Trim(),
            LicenseFileId = licenseFile.Id,
            ApprovalStatus = ApprovalStatus.Pending,
            UpdatedAtUtc = now
        };

        _db.DoctorProfiles.Add(profile);
        await _db.SaveChangesAsync(cancellationToken);

        var doctorUser = created.User with { ApprovalStatus = ApprovalStatus.Pending.ToString() };
        return await IssueAuthResponseAsync(doctorUser, clientIp, cancellationToken);
    }

    public async Task<AuthResponse> LoginAsync(
        LoginRequest request,
        string? clientIp,
        CancellationToken cancellationToken = default)
    {
        await ValidateOrThrowAsync(_loginValidator, request, cancellationToken);

        var user = await _identityStore.FindByEmailAsync(request.Email.Trim(), cancellationToken);
        if (user is null || user.IsDeleted)
        {
            throw DomainException.Unauthorized("invalid-credentials", "Invalid email or password.");
        }

        if (!user.IsActive)
        {
            throw DomainException.Forbidden("account-suspended", "This account has been suspended.");
        }

        var passwordValid = await _identityStore.CheckPasswordAsync(user.Id, request.Password, cancellationToken);
        if (!passwordValid)
        {
            throw DomainException.Unauthorized("invalid-credentials", "Invalid email or password.");
        }

        return await IssueAuthResponseAsync(user, clientIp, cancellationToken);
    }

    public async Task<AuthResponse> RefreshAsync(
        RefreshTokenRequest request,
        string? clientIp,
        CancellationToken cancellationToken = default)
    {
        await ValidateOrThrowAsync(_refreshValidator, request, cancellationToken);

        var now = _clock.UtcNow;
        var hash = _tokenService.ComputeSha256Hash(request.RefreshToken);

        var existingToken = await _db.RefreshTokens
            .FirstOrDefaultAsync(t => t.TokenHash == hash, cancellationToken);

        if (existingToken is null)
        {
            throw DomainException.Unauthorized("invalid-refresh-token", "Invalid refresh token.");
        }

        // Reuse detection: presenting an already-revoked token signals possible theft.
        // Immediately revoke ALL active tokens belonging to this user.
        if (existingToken.IsRevoked)
        {
            var userActiveTokens = await _db.RefreshTokens
                .Where(t => t.UserId == existingToken.UserId && t.RevokedAtUtc == null)
                .ToListAsync(cancellationToken);

            foreach (var activeToken in userActiveTokens)
            {
                activeToken.RevokedAtUtc = now;
            }

            await _db.SaveChangesAsync(cancellationToken);
            throw DomainException.Unauthorized(
                "refresh-token-reused",
                "Refresh token reuse detected. All active sessions have been revoked. Please sign in again.");
        }

        if (existingToken.IsExpired(now))
        {
            throw DomainException.Unauthorized("refresh-token-expired", "Refresh token has expired.");
        }

        var user = await _identityStore.FindByIdAsync(existingToken.UserId, cancellationToken);
        if (user is null || !user.IsActive || user.IsDeleted)
        {
            existingToken.RevokedAtUtc = now;
            await _db.SaveChangesAsync(cancellationToken);
            throw DomainException.Unauthorized("account-unavailable", "Account is no longer active.");
        }

        var rawNewRefreshToken = _tokenService.GenerateOpaqueRefreshToken();
        var newRefreshExpires = now.AddDays(_jwtOptions.RefreshTokenDays);

        var replacement = new RefreshToken
        {
            Id = Guid.NewGuid(),
            UserId = user.Id,
            TokenHash = _tokenService.ComputeSha256Hash(rawNewRefreshToken),
            CreatedAtUtc = now,
            ExpiresAtUtc = newRefreshExpires,
            CreatedByIp = clientIp
        };

        existingToken.RevokedAtUtc = now;
        existingToken.ReplacedByTokenId = replacement.Id;

        _db.RefreshTokens.Add(replacement);
        await _db.SaveChangesAsync(cancellationToken);

        var (accessToken, accessExpires) = _tokenService.GenerateAccessToken(
            user.Id,
            user.Email,
            user.Role,
            user.ApprovalStatus);

        return new AuthResponse(
            accessToken,
            accessExpires,
            rawNewRefreshToken,
            newRefreshExpires,
            MapSummary(user));
    }

    public async Task LogoutAsync(
        Guid userId,
        LogoutRequest request,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(request.RefreshToken))
        {
            return;
        }

        var hash = _tokenService.ComputeSha256Hash(request.RefreshToken);
        var token = await _db.RefreshTokens
            .FirstOrDefaultAsync(t => t.TokenHash == hash && t.UserId == userId, cancellationToken);

        if (token is not null && !token.IsRevoked)
        {
            token.RevokedAtUtc = _clock.UtcNow;
            await _db.SaveChangesAsync(cancellationToken);
        }
    }

    public async Task<UserSummaryDto> GetMeAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var user = await _identityStore.FindByIdAsync(userId, cancellationToken);
        if (user is null || !user.IsActive || user.IsDeleted)
        {
            throw DomainException.Unauthorized("account-unavailable", "Account is not active.");
        }

        return MapSummary(user);
    }

    public async Task<UserSummaryDto> UpdatePreferencesAsync(
        Guid userId,
        UpdatePreferencesRequest request,
        CancellationToken cancellationToken = default)
    {
        await ValidateOrThrowAsync(_preferencesValidator, request, cancellationToken);

        var updated = await _identityStore.UpdatePreferencesAsync(
            userId,
            request.FullName.Trim(),
            request.PreferredLocale.Trim(),
            string.IsNullOrWhiteSpace(request.CityArea) ? null : request.CityArea.Trim(),
            string.IsNullOrWhiteSpace(request.Email) ? null : request.Email.Trim(),
            string.IsNullOrWhiteSpace(request.PhoneNumber) ? null : request.PhoneNumber.Trim(),
            cancellationToken);

        return MapSummary(updated);
    }

    public async Task DeleteAccountAsync(
        Guid userId,
        DeleteAccountRequest request,
        CancellationToken cancellationToken = default)
    {
        await ValidateOrThrowAsync(_deleteAccountValidator, request, cancellationToken);

        var user = await _identityStore.FindByIdAsync(userId, cancellationToken);
        if (user is null || user.IsDeleted)
        {
            throw DomainException.NotFound("user-not-found", "User account not found.");
        }

        if (string.Equals(user.Role, UserRoles.Admin, StringComparison.OrdinalIgnoreCase))
        {
            throw DomainException.Forbidden(
                "admin-self-deletion-blocked",
                "Administrator accounts cannot be self-deleted to prevent platform lockout.");
        }

        var passwordValid = await _identityStore.CheckPasswordAsync(userId, request.CurrentPassword, cancellationToken);
        if (!passwordValid)
        {
            throw DomainException.Unauthorized("invalid-password", "Current password is incorrect.");
        }

        var now = _clock.UtcNow;

        // Revoke all active refresh tokens before anonymizing the user row.
        var activeTokens = await _db.RefreshTokens
            .Where(t => t.UserId == userId && t.RevokedAtUtc == null)
            .ToListAsync(cancellationToken);

        foreach (var token in activeTokens)
        {
            token.RevokedAtUtc = now;
        }

        await _db.SaveChangesAsync(cancellationToken);
        await _identityStore.AnonymizeAndDeleteAccountAsync(userId, now, cancellationToken);
    }

    private async Task<AuthResponse> IssueAuthResponseAsync(
        IdentityUserRecord user,
        string? clientIp,
        CancellationToken cancellationToken)
    {
        var now = _clock.UtcNow;
        var rawRefreshToken = _tokenService.GenerateOpaqueRefreshToken();
        var refreshExpires = now.AddDays(_jwtOptions.RefreshTokenDays);

        _db.RefreshTokens.Add(new RefreshToken
        {
            Id = Guid.NewGuid(),
            UserId = user.Id,
            TokenHash = _tokenService.ComputeSha256Hash(rawRefreshToken),
            CreatedAtUtc = now,
            ExpiresAtUtc = refreshExpires,
            CreatedByIp = clientIp
        });

        await _db.SaveChangesAsync(cancellationToken);

        var (accessToken, accessExpires) = _tokenService.GenerateAccessToken(
            user.Id,
            user.Email,
            user.Role,
            user.ApprovalStatus);

        return new AuthResponse(
            accessToken,
            accessExpires,
            rawRefreshToken,
            refreshExpires,
            MapSummary(user));
    }

    private static UserSummaryDto MapSummary(IdentityUserRecord user) =>
        new(
            user.Id,
            user.FullName,
            user.Email,
            user.Role,
            user.PreferredLocale,
            user.CityArea,
            user.ApprovalStatus,
            user.RejectionReason,
            user.PhoneNumber);

    private static async Task ValidateOrThrowAsync<T>(
        IValidator<T> validator,
        T instance,
        CancellationToken cancellationToken)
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
