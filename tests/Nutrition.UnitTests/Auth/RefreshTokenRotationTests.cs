using Microsoft.EntityFrameworkCore;
using Nutrition.Application.Auth;
using Nutrition.Application.Common.Interfaces;
using Nutrition.Domain.Enums;
using Nutrition.Domain.Exceptions;
using Xunit;

namespace Nutrition.UnitTests.Auth;

public sealed class RefreshTokenRotationTests
{
    [Fact]
    public async Task Refresh_RotatesToken_AndLinksReplacedByTokenId()
    {
        var userId = Guid.NewGuid();
        var store = new FakeIdentityAuthStore(
            new IdentityUserRecord(userId, "Ahmed Hassan", "ahmed@example.com", UserRoles.Patient, "ar", "Zamalek", true, false, null, null));

        await using var db = AccountDeletionGuardTests.CreateInMemoryDb();
        var service = AccountDeletionGuardTests.CreateAuthService(db, store);

        var login = await service.LoginAsync(new LoginRequest("ahmed@example.com", "Pass1234"), "127.0.0.1");
        var refreshed = await service.RefreshAsync(new RefreshTokenRequest(login.RefreshToken), "127.0.0.1");

        Assert.NotEqual(login.RefreshToken, refreshed.RefreshToken);
        Assert.NotEmpty(refreshed.AccessToken);

        var tokens = await db.RefreshTokens.OrderBy(t => t.CreatedAtUtc).ToListAsync();
        Assert.Equal(2, tokens.Count);
        Assert.NotNull(tokens[0].RevokedAtUtc);
        Assert.Equal(tokens[1].Id, tokens[0].ReplacedByTokenId);
        Assert.Null(tokens[1].RevokedAtUtc);
    }

    [Fact]
    public async Task Refresh_ReusingRevokedToken_RevokesAllActiveUserTokens()
    {
        var userId = Guid.NewGuid();
        var store = new FakeIdentityAuthStore(
            new IdentityUserRecord(userId, "Ahmed Hassan", "ahmed@example.com", UserRoles.Patient, "ar", "Zamalek", true, false, null, null));

        await using var db = AccountDeletionGuardTests.CreateInMemoryDb();
        var service = AccountDeletionGuardTests.CreateAuthService(db, store);

        var login = await service.LoginAsync(new LoginRequest("ahmed@example.com", "Pass1234"), "127.0.0.1");
        var refreshed = await service.RefreshAsync(new RefreshTokenRequest(login.RefreshToken), "127.0.0.1");

        // Attacker replays the already-rotated (revoked) original refresh token.
        var ex = await Assert.ThrowsAsync<DomainException>(() =>
            service.RefreshAsync(new RefreshTokenRequest(login.RefreshToken), "10.0.0.9"));

        Assert.Equal(401, ex.StatusCode);
        Assert.Equal("refresh-token-reused", ex.ErrorCode);

        // The legitimate replacement token must now also be revoked.
        var tokens = await db.RefreshTokens.Where(t => t.UserId == userId).ToListAsync();
        Assert.Equal(2, tokens.Count);
        Assert.All(tokens, t => Assert.NotNull(t.RevokedAtUtc));

        // Trying the previously-valid replacement token now fails as well.
        await Assert.ThrowsAsync<DomainException>(() =>
            service.RefreshAsync(new RefreshTokenRequest(refreshed.RefreshToken), "127.0.0.1"));
    }
}
