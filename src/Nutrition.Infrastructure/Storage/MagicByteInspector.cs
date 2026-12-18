using Nutrition.Domain.Enums;

namespace Nutrition.Infrastructure.Storage;

public sealed record MagicByteValidationResult(bool IsValid, string Extension, string ContentType, string? ErrorMessage);

public static class MagicByteInspector
{
    public static MagicByteValidationResult Inspect(ReadOnlySpan<byte> header, string originalFileName, FileCategory category)
    {
        var ext = Path.GetExtension(originalFileName).ToLowerInvariant();
        if (string.IsNullOrWhiteSpace(ext))
        {
            return new MagicByteValidationResult(false, "", "", "File must have a valid extension.");
        }

        var isPdfAllowed = category is FileCategory.DoctorLicense or FileCategory.DietPlanPdf;
        var allowedExtensions = isPdfAllowed
            ? new[] { ".pdf", ".jpg", ".jpeg", ".png" }
            : new[] { ".jpg", ".jpeg", ".png", ".webp" };

        if (!allowedExtensions.Contains(ext))
        {
            return new MagicByteValidationResult(
                false,
                ext,
                "",
                $"File type '{ext}' is not allowed for {category}. Allowed: {string.Join(", ", allowedExtensions)}.");
        }

        if (ext is ".jpg" or ".jpeg")
        {
            var isJpeg = header.Length >= 3 && header[0] == 0xFF && header[1] == 0xD8 && header[2] == 0xFF;
            return isJpeg
                ? new MagicByteValidationResult(true, ".jpg", "image/jpeg", null)
                : new MagicByteValidationResult(false, ext, "", "File content does not match a valid JPEG image.");
        }

        if (ext == ".png")
        {
            var isPng = header.Length >= 8
                        && header[0] == 0x89 && header[1] == 0x50 && header[2] == 0x4E && header[3] == 0x47
                        && header[4] == 0x0D && header[5] == 0x0A && header[6] == 0x1A && header[7] == 0x0A;
            return isPng
                ? new MagicByteValidationResult(true, ".png", "image/png", null)
                : new MagicByteValidationResult(false, ext, "", "File content does not match a valid PNG image.");
        }

        if (ext == ".webp")
        {
            var isWebp = header.Length >= 12
                         && header[0] == (byte)'R' && header[1] == (byte)'I' && header[2] == (byte)'F' && header[3] == (byte)'F'
                         && header[8] == (byte)'W' && header[9] == (byte)'E' && header[10] == (byte)'B' && header[11] == (byte)'P';
            return isWebp
                ? new MagicByteValidationResult(true, ".webp", "image/webp", null)
                : new MagicByteValidationResult(false, ext, "", "File content does not match a valid WebP image.");
        }

        if (ext == ".pdf")
        {
            var isPdf = header.Length >= 5
                        && header[0] == 0x25 && header[1] == 0x50 && header[2] == 0x44
                        && header[3] == 0x46 && header[4] == 0x2D; // %PDF-
            return isPdf
                ? new MagicByteValidationResult(true, ".pdf", "application/pdf", null)
                : new MagicByteValidationResult(false, ext, "", "File content does not match a valid PDF document.");
        }

        return new MagicByteValidationResult(false, ext, "", "Unsupported file type.");
    }
}
