using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Nutrition.Application.Common.Interfaces;
using Nutrition.Application.Files;
using Nutrition.Domain.Enums;
using Nutrition.Domain.Exceptions;

namespace Nutrition.Application.Doctors;

public interface IDoctorProfileService
{
    Task<MyDoctorProfileDto> GetMyProfileAsync(Guid doctorId, CancellationToken cancellationToken = default);
    Task<MyDoctorProfileDto> UpdateMyProfileAsync(Guid doctorId, UpdateDoctorProfileRequest request, CancellationToken cancellationToken = default);
    Task<MyDoctorProfileDto> UploadAvatarAsync(Guid doctorId, Stream fileStream, string fileName, CancellationToken cancellationToken = default);
    Task<MyDoctorProfileDto> ResubmitVerificationAsync(Guid doctorId, string licenseNumber, Stream licenseStream, string fileName, CancellationToken cancellationToken = default);
}

public sealed class DoctorProfileService : IDoctorProfileService
{
    private readonly IAppDbContext _db;
    private readonly IIdentityAuthStore _identityStore;
    private readonly IFileService _fileService;
    private readonly IClock _clock;
    private readonly IValidator<UpdateDoctorProfileRequest> _updateValidator;

    public DoctorProfileService(
        IAppDbContext db,
        IIdentityAuthStore identityStore,
        IFileService fileService,
        IClock clock,
        IValidator<UpdateDoctorProfileRequest> updateValidator)
    {
        _db = db;
        _identityStore = identityStore;
        _fileService = fileService;
        _clock = clock;
        _updateValidator = updateValidator;
    }

    public async Task<MyDoctorProfileDto> GetMyProfileAsync(Guid doctorId, CancellationToken cancellationToken = default)
    {
        var user = await _identityStore.FindByIdAsync(doctorId, cancellationToken)
                   ?? throw DomainException.NotFound("doctor-not-found", "Doctor account not found.");

        var profile = await _db.DoctorProfiles
            .AsNoTracking()
            .FirstOrDefaultAsync(d => d.UserId == doctorId, cancellationToken)
            ?? throw DomainException.NotFound("doctor-profile-not-found", "Doctor profile not found.");

        return Map(user, profile);
    }

    public async Task<MyDoctorProfileDto> UpdateMyProfileAsync(
        Guid doctorId,
        UpdateDoctorProfileRequest request,
        CancellationToken cancellationToken = default)
    {
        var validation = await _updateValidator.ValidateAsync(request, cancellationToken);
        if (!validation.IsValid)
        {
            var errors = validation.Errors
                .GroupBy(e => e.PropertyName)
                .ToDictionary(g => g.Key, g => g.Select(e => e.ErrorMessage).ToArray());
            throw DomainException.BadRequest("validation-error", "One or more validation errors occurred.", errors);
        }

        var user = await _identityStore.FindByIdAsync(doctorId, cancellationToken)
                   ?? throw DomainException.NotFound("doctor-not-found", "Doctor account not found.");

        var profile = await _db.DoctorProfiles
            .FirstOrDefaultAsync(d => d.UserId == doctorId, cancellationToken)
            ?? throw DomainException.NotFound("doctor-profile-not-found", "Doctor profile not found.");

        profile.Specialty = request.Specialty.Trim();
        profile.Bio = string.IsNullOrWhiteSpace(request.Bio) ? null : request.Bio.Trim();
        profile.SessionPriceEgp = request.SessionPriceEgp;
        profile.SessionDurationMinutes = request.SessionDurationMinutes;
        profile.UpdatedAtUtc = _clock.UtcNow;

        await _db.SaveChangesAsync(cancellationToken);
        return Map(user, profile);
    }

    public async Task<MyDoctorProfileDto> UploadAvatarAsync(
        Guid doctorId,
        Stream fileStream,
        string fileName,
        CancellationToken cancellationToken = default)
    {
        var user = await _identityStore.FindByIdAsync(doctorId, cancellationToken)
                   ?? throw DomainException.NotFound("doctor-not-found", "Doctor account not found.");

        var profile = await _db.DoctorProfiles
            .FirstOrDefaultAsync(d => d.UserId == doctorId, cancellationToken)
            ?? throw DomainException.NotFound("doctor-profile-not-found", "Doctor profile not found.");

        var stored = await _fileService.UploadPrivateFileAsync(
            doctorId,
            FileCategory.DoctorAvatar,
            fileStream,
            fileName,
            cancellationToken);

        profile.AvatarFileId = stored.Id;
        profile.UpdatedAtUtc = _clock.UtcNow;
        await _db.SaveChangesAsync(cancellationToken);

        return Map(user, profile);
    }

    public async Task<MyDoctorProfileDto> ResubmitVerificationAsync(
        Guid doctorId,
        string licenseNumber,
        Stream licenseStream,
        string fileName,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(licenseNumber) || licenseNumber.Trim().Length < 3)
        {
            throw DomainException.BadRequest("invalid-license-number", "License number must be at least 3 characters.");
        }

        var user = await _identityStore.FindByIdAsync(doctorId, cancellationToken)
                   ?? throw DomainException.NotFound("doctor-not-found", "Doctor account not found.");

        var profile = await _db.DoctorProfiles
            .FirstOrDefaultAsync(d => d.UserId == doctorId, cancellationToken)
            ?? throw DomainException.NotFound("doctor-profile-not-found", "Doctor profile not found.");

        if (profile.ApprovalStatus != ApprovalStatus.Rejected)
        {
            throw DomainException.Conflict(
                "resubmit-not-allowed",
                "Verification can only be resubmitted when your previous submission was rejected.");
        }

        var stored = await _fileService.UploadPrivateFileAsync(
            doctorId,
            FileCategory.DoctorLicense,
            licenseStream,
            fileName,
            cancellationToken);

        profile.LicenseNumber = licenseNumber.Trim();
        profile.LicenseFileId = stored.Id;
        profile.ApprovalStatus = ApprovalStatus.Pending;
        profile.RejectionReason = null;
        profile.ApprovedByAdminId = null;
        profile.ApprovedAtUtc = null;
        profile.UpdatedAtUtc = _clock.UtcNow;

        await _db.SaveChangesAsync(cancellationToken);
        return Map(user, profile);
    }

    private static MyDoctorProfileDto Map(IdentityUserRecord user, Domain.Entities.DoctorProfile profile) =>
        new(
            profile.UserId,
            user.FullName,
            user.Email,
            profile.Specialty,
            profile.Bio,
            profile.SessionPriceEgp,
            profile.SessionDurationMinutes,
            profile.LicenseNumber,
            profile.LicenseFileId,
            profile.AvatarFileId,
            profile.AvatarFileId.HasValue ? $"/api/v1/files/{profile.AvatarFileId.Value}" : null,
            profile.ApprovalStatus.ToString(),
            profile.RejectionReason,
            profile.AverageRating,
            profile.ReviewCount);
}
