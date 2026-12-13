namespace Nutrition.Application.Common.Options;

public sealed class FcmOptions
{
    public const string SectionName = "Fcm";

    public bool Enabled { get; set; } = false;
    public string? ServiceAccountJsonPath { get; set; }
}
