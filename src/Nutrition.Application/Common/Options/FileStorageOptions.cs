namespace Nutrition.Application.Common.Options;

public sealed class FileStorageOptions
{
    public const string SectionName = "FileStorage";

    public string RootPath { get; set; } = @"D:\NutritionData\PrivateFiles";
    public long MaxImageBytes { get; set; } = 5 * 1024 * 1024;
    public long MaxLicenseBytes { get; set; } = 10 * 1024 * 1024;
}
