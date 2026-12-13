using Nutrition.Domain.Enums;
using Nutrition.Infrastructure.Storage;
using Xunit;

namespace Nutrition.UnitTests.Files;

public sealed class MagicByteInspectorTests
{
    [Fact]
    public void RejectsExecutableRenamedToJpg()
    {
        // Windows PE executable header ("MZ") spoofed as license.jpg
        byte[] exeBytes = [0x4D, 0x5A, 0x90, 0x00, 0x03, 0x00, 0x00, 0x00];

        var result = MagicByteInspector.Inspect(exeBytes, "license.jpg", FileCategory.DoctorLicense);

        Assert.False(result.IsValid);
    }

    [Fact]
    public void AcceptsValidPdfForDoctorLicense_AndRejectsPdfForDoctorAvatar()
    {
        byte[] pdfBytes = "%PDF-1.7\n"u8.ToArray();

        var licenseResult = MagicByteInspector.Inspect(pdfBytes, "medical-license.pdf", FileCategory.DoctorLicense);
        var avatarResult = MagicByteInspector.Inspect(pdfBytes, "avatar.pdf", FileCategory.DoctorAvatar);

        Assert.True(licenseResult.IsValid);
        Assert.Equal("application/pdf", licenseResult.ContentType);
        Assert.False(avatarResult.IsValid);
    }

    [Fact]
    public void AcceptsValidJpegAndPngHeaders()
    {
        byte[] jpegBytes = [0xFF, 0xD8, 0xFF, 0xE0, 0x00, 0x10];
        byte[] pngBytes = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];

        var jpeg = MagicByteInspector.Inspect(jpegBytes, "photo.jpeg", FileCategory.DoctorAvatar);
        var png = MagicByteInspector.Inspect(pngBytes, "proof.png", FileCategory.PaymentScreenshot);

        Assert.True(jpeg.IsValid);
        Assert.Equal("image/jpeg", jpeg.ContentType);
        Assert.True(png.IsValid);
        Assert.Equal("image/png", png.ContentType);
    }
}
