namespace Nutrition.Infrastructure.Time;

public static class CairoTimeHelper
{
    private static readonly TimeZoneInfo CairoTimeZone = ResolveCairoTimeZone();

    public static DateTime ToCairoTime(DateTime utcDateTime)
    {
        var utc = utcDateTime.Kind == DateTimeKind.Utc
            ? utcDateTime
            : DateTime.SpecifyKind(utcDateTime, DateTimeKind.Utc);

        return TimeZoneInfo.ConvertTimeFromUtc(utc, CairoTimeZone);
    }

    public static DateTime ToUtcFromCairo(DateTime cairoLocalDateTime)
    {
        var unspecified = DateTime.SpecifyKind(cairoLocalDateTime, DateTimeKind.Unspecified);
        return TimeZoneInfo.ConvertTimeToUtc(unspecified, CairoTimeZone);
    }

    private static TimeZoneInfo ResolveCairoTimeZone()
    {
        try
        {
            return TimeZoneInfo.FindSystemTimeZoneById("Africa/Cairo");
        }
        catch (TimeZoneNotFoundException)
        {
            return TimeZoneInfo.FindSystemTimeZoneById("Egypt Standard Time");
        }
    }
}
