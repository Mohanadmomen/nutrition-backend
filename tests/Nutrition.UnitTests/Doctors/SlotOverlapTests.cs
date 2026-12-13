using Nutrition.Application.Doctors;
using Nutrition.Domain.Entities;
using Nutrition.Domain.Enums;
using Nutrition.Domain.Exceptions;
using Nutrition.UnitTests.Auth;
using Xunit;

namespace Nutrition.UnitTests.Doctors;

public sealed class SlotOverlapTests
{
    [Fact]
    public async Task CreateSlot_RejectsOverlappingSlot_With409_AndAllowsAdjacentSlot()
    {
        var doctorId = Guid.NewGuid();
        var now = new DateTime(2026, 12, 12, 10, 0, 0, DateTimeKind.Utc);
        var clock = new FakeClock(now);

        await using var db = AccountDeletionGuardTests.CreateInMemoryDb();
        db.DoctorProfiles.Add(new DoctorProfile
        {
            UserId = doctorId,
            Specialty = "Clinical Nutrition",
            SessionPriceEgp = 450m,
            SessionDurationMinutes = 45,
            LicenseNumber = "EG-9981",
            LicenseFileId = Guid.NewGuid(),
            ApprovalStatus = ApprovalStatus.Approved,
            UpdatedAtUtc = now
        });
        await db.SaveChangesAsync();

        var service = new DoctorSlotService(
            db,
            clock,
            new CreateSlotRequestValidator(),
            new CreateBulkSlotsRequestValidator());

        // 14:00 - 14:45 UTC
        await service.CreateSlotAsync(doctorId, new CreateSlotRequest(
            new DateTime(2026, 12, 15, 14, 0, 0, DateTimeKind.Utc),
            new DateTime(2026, 12, 15, 14, 45, 0, DateTimeKind.Utc)));

        // Overlapping 14:30 - 15:15 UTC must fail with 409 Conflict
        var ex = await Assert.ThrowsAsync<DomainException>(() =>
            service.CreateSlotAsync(doctorId, new CreateSlotRequest(
                new DateTime(2026, 12, 15, 14, 30, 0, DateTimeKind.Utc),
                new DateTime(2026, 12, 15, 15, 15, 0, DateTimeKind.Utc))));
        Assert.Equal(409, ex.StatusCode);

        // Adjacent 14:45 - 15:30 UTC must succeed
        var adjacent = await service.CreateSlotAsync(doctorId, new CreateSlotRequest(
            new DateTime(2026, 12, 15, 14, 45, 0, DateTimeKind.Utc),
            new DateTime(2026, 12, 15, 15, 30, 0, DateTimeKind.Utc)));
        Assert.Equal(new DateTime(2026, 12, 15, 14, 45, 0, DateTimeKind.Utc), adjacent.StartAtUtc);
    }

    [Fact]
    public async Task CreateSlot_BlocksPendingDoctor_With403()
    {
        var doctorId = Guid.NewGuid();
        var now = new DateTime(2026, 12, 12, 10, 0, 0, DateTimeKind.Utc);
        var clock = new FakeClock(now);

        await using var db = AccountDeletionGuardTests.CreateInMemoryDb();
        db.DoctorProfiles.Add(new DoctorProfile
        {
            UserId = doctorId,
            Specialty = "Sports Nutrition",
            SessionPriceEgp = 500m,
            SessionDurationMinutes = 45,
            LicenseNumber = "EG-1122",
            LicenseFileId = Guid.NewGuid(),
            ApprovalStatus = ApprovalStatus.Pending,
            UpdatedAtUtc = now
        });
        await db.SaveChangesAsync();

        var service = new DoctorSlotService(
            db,
            clock,
            new CreateSlotRequestValidator(),
            new CreateBulkSlotsRequestValidator());

        var ex = await Assert.ThrowsAsync<DomainException>(() =>
            service.CreateSlotAsync(doctorId, new CreateSlotRequest(
                now.AddDays(1),
                now.AddDays(1).AddMinutes(45))));

        Assert.Equal(403, ex.StatusCode);
    }
}
