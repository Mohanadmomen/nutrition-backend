namespace Nutrition.Application.Common.Options;

public sealed class ManualPaymentOptions
{
    public const string SectionName = "ManualPayment";

    public string InstaPayHandle { get; set; } = "nourishegypt@instapay";
    public string VodafoneCashNumber { get; set; } = "01000000000";
    public string AccountHolderName { get; set; } = "Nourish Egypt Nutrition LLC";
    public int HoldDurationMinutes { get; set; } = 30;
}
