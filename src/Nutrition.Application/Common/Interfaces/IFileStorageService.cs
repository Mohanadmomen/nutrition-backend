using Nutrition.Domain.Enums;

namespace Nutrition.Application.Common.Interfaces;

public sealed record SavedFileDescriptor(
    string RelativePath,
    string ContentType,
    long SizeBytes,
    string Sha256Hash);

public interface IFileStorageService
{
    Task<SavedFileDescriptor> SavePrivateFileAsync(
        Stream content,
        string originalFileName,
        FileCategory category,
        CancellationToken cancellationToken = default);

    Stream OpenRead(string relativePath);
    void TryDelete(string relativePath);
}
