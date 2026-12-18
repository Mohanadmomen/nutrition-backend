using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Nutrition.Application.Auth;
using Nutrition.Application.Common.Interfaces;
using Nutrition.Application.Common.Options;
using Nutrition.Application.Doctors;
using Nutrition.Application.Files;
using Nutrition.Domain.Entities;
using Nutrition.Domain.Enums;
using Nutrition.Domain.Exceptions;
using Nutrition.Infrastructure.Identity;
using Nutrition.Infrastructure.Persistence;
using Xunit;

namespace Nutrition.UnitTests.Auth;

public sealed class AccountDeletionGuardTests
{
    [Fact]
    public async Task DeleteAccount_BlocksAdminSelfDeletion_With403()
    {
        var adminId = Guid.NewGuid();
        var store = new FakeIdentityAuthStore(new IdentityUserRecord(
            adminId, "Admin User", "admin@nutrition.eg", UserRoles.Admin, "ar", null, true, false, null, null));

        await using var db = CreateInMemoryDb();
        var service = CreateAuthService(db, store);

        var ex = await Assert.ThrowsAsync<DomainException>(() =>
            service.DeleteAccountAsync(adminId, new DeleteAccountRequest("ValidPass123")));

        Assert.Equal(403, ex.StatusCode);
        Assert.Equal("admin-self-deletion-blocked", ex.ErrorCode);
        Assert.False(store.AnonymizeCalled);
    }

    [Fact]
    public async Task DeleteAccount_RejectsInvalidPassword_With401()
    {
        var patientId = Guid.NewGuid();
        var store = new FakeIdentityAuthStore(
            new IdentityUserRecord(patientId, "Mona Ali", "mona@example.com", UserRoles.Patient, "ar", "Maadi", true, false, null, null),
            passwordValid: false);

        await using var db = CreateInMemoryDb();
        var service = CreateAuthService(db, store);

        var ex = await Assert.ThrowsAsync<DomainException>(() =>
            service.DeleteAccountAsync(patientId, new DeleteAccountRequest("WrongPass1")));

        Assert.Equal(401, ex.StatusCode);
        Assert.Equal("invalid-password", ex.ErrorCode);
        Assert.False(store.AnonymizeCalled);
    }

    [Fact]
    public async Task DeleteAccount_ValidPatient_RevokesAllTokensAndAnonymizes()
    {
        var patientId = Guid.NewGuid();
        var store = new FakeIdentityAuthStore(
            new IdentityUserRecord(patientId, "Mona Ali", "mona@example.com", UserRoles.Patient, "ar", "Maadi", true, false, null, null));

        await using var db = CreateInMemoryDb();
        db.RefreshTokens.Add(new RefreshToken
        {
            Id = Guid.NewGuid(),
            UserId = patientId,
            TokenHash = "HASH_1",
            CreatedAtUtc = new DateTime(2026, 12, 12, 10, 0, 0, DateTimeKind.Utc),
            ExpiresAtUtc = new DateTime(2026, 12, 26, 10, 0, 0, DateTimeKind.Utc)
        });
        await db.SaveChangesAsync();

        var service = CreateAuthService(db, store);
        await service.DeleteAccountAsync(patientId, new DeleteAccountRequest("ValidPass123"));

        Assert.True(store.AnonymizeCalled);
        var tokens = await db.RefreshTokens.Where(t => t.UserId == patientId).ToListAsync();
        Assert.All(tokens, t => Assert.NotNull(t.RevokedAtUtc));
    }

    internal static AppDbContext CreateInMemoryDb()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        return new AppDbContext(options);
    }

    internal static AuthService CreateAuthService(AppDbContext db, FakeIdentityAuthStore store, FakeClock? clock = null)
    {
        var effectiveClock = clock ?? new FakeClock(new DateTime(2026, 12, 12, 12, 0, 0, DateTimeKind.Utc));
        var jwtOptions = Options.Create(new JwtOptions
        {
            Issuer = "Nutrition.Test",
            Audience = "Nutrition.Mobile",
            SigningKey = "THIS_IS_A_TEST_SIGNING_KEY_AT_LEAST_32_CHARS_LONG",
            AccessTokenMinutes = 15,
            RefreshTokenDays = 14
        });

        var tokenService = new JwtTokenService(jwtOptions, effectiveClock);
        var fileService = new FakeFileService();

        return new AuthService(
            db,
            store,
            tokenService,
            effectiveClock,
            jwtOptions,
            fileService,
            new RegisterPatientRequestValidator(),
            new RegisterDoctorRequestValidator(),
            new LoginRequestValidator(),
            new RefreshTokenRequestValidator(),
            new UpdatePreferencesRequestValidator(),
            new DeleteAccountRequestValidator());
    }
}

internal sealed class FakeClock : IClock
{
    public FakeClock(DateTime utcNow) => UtcNow = utcNow;
    public DateTime UtcNow { get; set; }
}

internal sealed class FakeIdentityAuthStore : IIdentityAuthStore
{
    private readonly IdentityUserRecord _user;
    private readonly bool _passwordValid;

    public bool AnonymizeCalled { get; private set; }

    public FakeIdentityAuthStore(IdentityUserRecord user, bool passwordValid = true)
    {
        _user = user;
        _passwordValid = passwordValid;
    }

    public Task<IdentityUserRecord?> FindByIdAsync(Guid userId, CancellationToken cancellationToken = default) =>
        Task.FromResult<IdentityUserRecord?>(userId == _user.Id ? _user : null);

    public Task<IdentityUserRecord?> FindByEmailAsync(string email, CancellationToken cancellationToken = default) =>
        Task.FromResult<IdentityUserRecord?>(
            string.Equals(email, _user.Email, StringComparison.OrdinalIgnoreCase) ? _user : null);

    public Task<bool> CheckPasswordAsync(Guid userId, string password, CancellationToken cancellationToken = default) =>
        Task.FromResult(_passwordValid);

    public Task<CreateUserResult> CreatePatientAsync(
        string fullName, string email, string password, string preferredLocale, string? cityArea, DateTime createdAtUtc, CancellationToken cancellationToken = default) =>
        Task.FromResult(new CreateUserResult(true, _user, []));

    public Task<CreateUserResult> CreateDoctorUserAsync(
        string fullName, string email, string password, string preferredLocale, string? cityArea, DateTime createdAtUtc, CancellationToken cancellationToken = default) =>
        Task.FromResult(new CreateUserResult(true, _user, []));

    public Task<Dictionary<Guid, PublicUserBasicInfo>> GetActiveUsersByIdsAsync(
        IEnumerable<Guid> userIds, CancellationToken cancellationToken = default) =>
        Task.FromResult(new Dictionary<Guid, PublicUserBasicInfo>
        {
            [_user.Id] = new PublicUserBasicInfo(_user.Id, _user.FullName, _user.CityArea)
        });

    public Task<Dictionary<Guid, PublicUserBasicInfo>> GetAllUsersByIdsAsync(
        IEnumerable<Guid> userIds, CancellationToken cancellationToken = default) =>
        GetActiveUsersByIdsAsync(userIds, cancellationToken);

    public Task<IReadOnlyList<IdentityUserRecord>> SearchUsersAsync(
        string? search, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<IdentityUserRecord>>([_user]);

    public Task<CreateUserResult> CreateRestaurantOwnerUserAsync(
        string fullName, string email, string password, string preferredLocale, DateTime createdAtUtc, CancellationToken cancellationToken = default) =>
        Task.FromResult(new CreateUserResult(true, _user, []));

    public Task SetUserActiveStatusAsync(Guid userId, bool isActive, CancellationToken cancellationToken = default) =>
        Task.CompletedTask;

    public Task<IdentityUserRecord> UpdatePreferencesAsync(
        Guid userId,
        string fullName,
        string preferredLocale,
        string? cityArea,
        string? email = null,
        string? phoneNumber = null,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(_user with
        {
            FullName = fullName,
            PreferredLocale = preferredLocale,
            CityArea = cityArea,
            Email = email ?? _user.Email,
            PhoneNumber = phoneNumber ?? _user.PhoneNumber
        });

    public Task AnonymizeAndDeleteAccountAsync(Guid userId, DateTime deletedAtUtc, CancellationToken cancellationToken = default)
    {
        AnonymizeCalled = true;
        return Task.CompletedTask;
    }
}

internal sealed class FakeFileService : IFileService
{
    public Task<StoredFile> UploadPrivateFileAsync(
        Guid ownerUserId, FileCategory category, Stream content, string originalFileName, CancellationToken cancellationToken = default) =>
        Task.FromResult(new StoredFile
        {
            Id = Guid.NewGuid(),
            OwnerUserId = ownerUserId,
            Category = category,
            OriginalFileName = originalFileName,
            RelativePath = $"{category}/fake.pdf",
            ContentType = "application/pdf",
            SizeBytes = 100,
            Sha256Hash = "FAKEHASH",
            CreatedAtUtc = DateTime.UtcNow
        });

    public Task<FileDownloadResult> OpenAuthorizedFileAsync(
        Guid fileId, Guid requesterUserId, string requesterRole, CancellationToken cancellationToken = default) =>
        throw new NotImplementedException();
}
