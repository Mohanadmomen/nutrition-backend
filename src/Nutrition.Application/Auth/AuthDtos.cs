namespace Nutrition.Application.Auth;

public sealed record RegisterPatientRequest(
    string FullName,
    string Email,
    string Password,
    string? PreferredLocale,
    string? CityArea);

public sealed record LoginRequest(
    string Email,
    string Password);

public sealed record RefreshTokenRequest(
    string RefreshToken);

public sealed record LogoutRequest(
    string? RefreshToken,
    string? FcmToken);

public sealed record UpdatePreferencesRequest(
    string FullName,
    string PreferredLocale,
    string? CityArea,
    string? Email = null,
    string? PhoneNumber = null);

public sealed record DeleteAccountRequest(
    string CurrentPassword);

public sealed record UserSummaryDto(
    Guid Id,
    string FullName,
    string Email,
    string Role,
    string PreferredLocale,
    string? CityArea,
    string? ApprovalStatus,
    string? RejectionReason,
    string? PhoneNumber = null);

public sealed record AuthResponse(
    string AccessToken,
    DateTime ExpiresAtUtc,
    string RefreshToken,
    DateTime RefreshTokenExpiresAtUtc,
    UserSummaryDto User);

public sealed record PrivacyPolicySectionDto(
    string Heading,
    string Body);

public sealed record PrivacyPolicyDto(
    string Locale,
    string Title,
    DateTime LastUpdatedUtc,
    IReadOnlyList<PrivacyPolicySectionDto> Sections);
