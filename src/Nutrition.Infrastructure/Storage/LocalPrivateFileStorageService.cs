using System.Security.Cryptography;
using Microsoft.Extensions.Options;
using Nutrition.Application.Common.Interfaces;
using Nutrition.Application.Common.Options;
using Nutrition.Domain.Enums;
using Nutrition.Domain.Exceptions;

namespace Nutrition.Infrastructure.Storage;

public sealed class LocalPrivateFileStorageService : IFileStorageService
{
    private readonly FileStorageOptions _options;
    private readonly IClock _clock;

    public LocalPrivateFileStorageService(IOptions<FileStorageOptions> options, IClock clock)
    {
        _options = options.Value;
        _clock = clock;
    }

    public async Task<SavedFileDescriptor> SavePrivateFileAsync(
        Stream content,
        string originalFileName,
        FileCategory category,
        CancellationToken cancellationToken = default)
    {
        if (content is null)
        {
            throw DomainException.BadRequest("empty-file", "Uploaded file is required.");
        }

        var maxBytes = category == FileCategory.DoctorLicense
            ? _options.MaxLicenseBytes
            : _options.MaxImageBytes;

        using var buffer = new MemoryStream();
        var chunk = new byte[81920];
        long totalRead = 0;
        int bytesRead;

        while ((bytesRead = await content.ReadAsync(chunk, cancellationToken)) > 0)
        {
            totalRead += bytesRead;
            if (totalRead > maxBytes)
            {
                throw DomainException.BadRequest(
                    "file-too-large",
                    $"File exceeds the maximum allowed size of {maxBytes / (1024 * 1024)} MB.");
            }
            await buffer.WriteAsync(chunk.AsMemory(0, bytesRead), cancellationToken);
        }

        if (totalRead == 0)
        {
            throw DomainException.BadRequest("empty-file", "Uploaded file cannot be empty.");
        }

        var data = buffer.ToArray();
        var inspection = MagicByteInspector.Inspect(data.AsSpan(0, Math.Min(16, data.Length)), originalFileName, category);
        if (!inspection.IsValid)
        {
            throw DomainException.BadRequest("invalid-file-signature", inspection.ErrorMessage ?? "Invalid file content.");
        }

        var now = _clock.UtcNow;
        var relativePath = Path.Combine(
            category.ToString(),
            now.ToString("yyyy"),
            now.ToString("MM"),
            $"{Guid.NewGuid():N}{inspection.Extension}");

        var fullPath = ResolveSafePath(relativePath);
        Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);

        await File.WriteAllBytesAsync(fullPath, data, cancellationToken);

        var hash = Convert.ToHexString(SHA256.HashData(data));
        return new SavedFileDescriptor(
            relativePath.Replace('\\', '/'),
            inspection.ContentType,
            totalRead,
            hash);
    }

    public Stream OpenRead(string relativePath)
    {
        var fullPath = ResolveSafePath(relativePath);
        if (!File.Exists(fullPath))
        {
            throw DomainException.NotFound("file-missing-on-disk", "The requested file is no longer available.");
        }

        return new FileStream(fullPath, FileMode.Open, FileAccess.Read, FileShare.Read);
    }

    public void TryDelete(string relativePath)
    {
        try
        {
            var fullPath = ResolveSafePath(relativePath);
            if (File.Exists(fullPath))
            {
                File.Delete(fullPath);
            }
        }
        catch
        {
            // Best-effort cleanup only.
        }
    }

    private string ResolveSafePath(string relativePath)
    {
        var rootFull = Path.GetFullPath(_options.RootPath);
        var normalizedRelative = relativePath.Replace('/', Path.DirectorySeparatorChar);
        var combined = Path.GetFullPath(Path.Combine(rootFull, normalizedRelative));

        if (!combined.StartsWith(rootFull, StringComparison.OrdinalIgnoreCase))
        {
            throw DomainException.Forbidden("invalid-file-path", "Invalid file path.");
        }

        return combined;
    }
}
