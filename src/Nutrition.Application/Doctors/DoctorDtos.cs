namespace Nutrition.Application.Doctors;

public sealed record RegisterDoctorRequest(
    string FullName,
    string Email,
    string Password,
    string Specialty,
    decimal SessionPriceEgp,
    int SessionDurationMinutes,
    string LicenseNumber,
    string? PreferredLocale,
    string? CityArea,
    string? Bio);

public sealed record DoctorDirectoryQuery(
    string? Specialty = null,
    decimal? MinRating = null,
    decimal? MaxPrice = null,
    string? Search = null,
    int Page = 1,
    int PageSize = 20);

public sealed record DoctorListItemDto(
    Guid DoctorId,
    string FullName,
    string Specialty,
    decimal SessionPriceEgp,
    int SessionDurationMinutes,
    decimal AverageRating,
    int ReviewCount,
    string? AvatarUrl);

public sealed record DoctorDetailDto(
    Guid DoctorId,
    string FullName,
    string Specialty,
    string? Bio,
    decimal SessionPriceEgp,
    int SessionDurationMinutes,
    decimal AverageRating,
    int ReviewCount,
    string? AvatarUrl);

public sealed record MyDoctorProfileDto(
    Guid DoctorId,
    string FullName,
    string Email,
    string Specialty,
    string? Bio,
    decimal SessionPriceEgp,
    int SessionDurationMinutes,
    string LicenseNumber,
    Guid LicenseFileId,
    Guid? AvatarFileId,
    string? AvatarUrl,
    string ApprovalStatus,
    string? RejectionReason,
    decimal AverageRating,
    int ReviewCount);

public sealed record UpdateDoctorProfileRequest(
    string Specialty,
    string? Bio,
    decimal SessionPriceEgp,
    int SessionDurationMinutes);

public sealed record DoctorSlotDto(
    Guid Id,
    Guid DoctorId,
    DateTime StartAtUtc,
    DateTime EndAtUtc,
    bool IsCancelledByDoctor);

public sealed record CreateSlotRequest(
    DateTime StartAtUtc,
    DateTime EndAtUtc);

public sealed record CreateBulkSlotsRequest(
    DateOnly StartDateUtc,
    DateOnly EndDateUtc,
    int[] DaysOfWeek,
    TimeOnly SlotStartTimeUtc,
    int DurationMinutes,
    int SlotsPerDay,
    int GapMinutes = 0);
