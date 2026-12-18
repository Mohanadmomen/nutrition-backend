using Microsoft.EntityFrameworkCore;
using Nutrition.Application.Common.Interfaces;
using Nutrition.Domain.Entities;
using Nutrition.Domain.Enums;
using Nutrition.Domain.Exceptions;

namespace Nutrition.Application.Files;

public sealed record FileDownloadResult(
    Stream Stream,
    string ContentType,
    string OriginalFileName);

public interface IFileService
{
    Task<StoredFile> UploadPrivateFileAsync(
        Guid ownerUserId,
        FileCategory category,
        Stream content,
        string originalFileName,
        CancellationToken cancellationToken = default);

    Task<FileDownloadResult> OpenAuthorizedFileAsync(
        Guid fileId,
        Guid requesterUserId,
        string requesterRole,
        CancellationToken cancellationToken = default);
}

public sealed class FileService : IFileService
{
    private readonly IAppDbContext _db;
    private readonly IFileStorageService _storage;
    private readonly IClock _clock;

    public FileService(IAppDbContext db, IFileStorageService storage, IClock clock)
    {
        _db = db;
        _storage = storage;
        _clock = clock;
    }

    public async Task<StoredFile> UploadPrivateFileAsync(
        Guid ownerUserId,
        FileCategory category,
        Stream content,
        string originalFileName,
        CancellationToken cancellationToken = default)
    {
        var saved = await _storage.SavePrivateFileAsync(content, originalFileName, category, cancellationToken);

        var entity = new StoredFile
        {
            Id = Guid.NewGuid(),
            OwnerUserId = ownerUserId,
            Category = category,
            OriginalFileName = Path.GetFileName(originalFileName).Trim(),
            RelativePath = saved.RelativePath,
            ContentType = saved.ContentType,
            SizeBytes = saved.SizeBytes,
            Sha256Hash = saved.Sha256Hash,
            IsDeleted = false,
            CreatedAtUtc = _clock.UtcNow
        };

        _db.StoredFiles.Add(entity);
        await _db.SaveChangesAsync(cancellationToken);
        return entity;
    }

    public async Task<FileDownloadResult> OpenAuthorizedFileAsync(
        Guid fileId,
        Guid requesterUserId,
        string requesterRole,
        CancellationToken cancellationToken = default)
    {
        var file = await _db.StoredFiles
            .AsNoTracking()
            .FirstOrDefaultAsync(f => f.Id == fileId && !f.IsDeleted, cancellationToken);

        if (file is null)
        {
            throw DomainException.NotFound("file-not-found", "The requested file was not found.");
        }

        var isAllowed = string.Equals(requesterRole, UserRoles.Admin, StringComparison.OrdinalIgnoreCase)
                        || file.OwnerUserId == requesterUserId;

        if (!isAllowed && file.Category == FileCategory.DoctorAvatar)
        {
            isAllowed = await _db.DoctorProfiles
                .AsNoTracking()
                .AnyAsync(
                    d => d.AvatarFileId == file.Id && d.ApprovalStatus == ApprovalStatus.Approved,
                    cancellationToken);
        }

        if (!isAllowed && file.Category == FileCategory.RestaurantPhoto)
        {
            isAllowed = await _db.Restaurants
                .AsNoTracking()
                .AnyAsync(
                    r => r.ImageFileId == file.Id && r.ApprovalStatus == ApprovalStatus.Approved && r.IsActive,
                    cancellationToken);
        }

        if (!isAllowed && file.Category == FileCategory.DietPlanPdf)
        {
            isAllowed = await _db.BookingDietPlans
                .AsNoTracking()
                .AnyAsync(
                    p => p.PdfFileId == file.Id && (p.PatientId == requesterUserId || p.DoctorId == requesterUserId),
                    cancellationToken);
        }

        if (!isAllowed)
        {
            throw DomainException.Forbidden("file-access-denied", "You do not have permission to access this file.");
        }

        var stream = _storage.OpenRead(file.RelativePath);
        return new FileDownloadResult(stream, file.ContentType, file.OriginalFileName);
    }
}
