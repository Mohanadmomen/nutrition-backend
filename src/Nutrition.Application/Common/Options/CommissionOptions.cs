namespace Nutrition.Application.Common.Options;

public sealed class CommissionOptions
{
    public const string SectionName = "Commission";
    public decimal DefaultRate { get; set; } = 0.1500m;
}
