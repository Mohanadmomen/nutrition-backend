namespace Nutrition.Application.Common.Interfaces;

public sealed record TokenPairResult(
    string AccessToken,
    DateTime AccessTokenExpiresAtUtc,
    string RefreshToken,
    DateTime RefreshTokenExpiresAtUtc);

public interface ITokenService
{
    (string Token, DateTime ExpiresAtUtc) GenerateAccessToken(
        Guid userId,
        string email,
        string role,
        string? approvalStatus);

    string GenerateOpaqueRefreshToken();
    string ComputeSha256Hash(string rawToken);
}
