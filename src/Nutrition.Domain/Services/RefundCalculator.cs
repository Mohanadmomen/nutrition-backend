using Nutrition.Domain.Enums;

namespace Nutrition.Domain.Services;

public static class RefundCalculator
{
    public static readonly TimeSpan FullRefundLeadTime = TimeSpan.FromHours(24);

    public static RefundEligibility CalculateForPatientCancellation(
        BookingStatus currentStatus,
        DateTime sessionStartAtUtc,
        DateTime cancelledAtUtc)
    {
        if (currentStatus != BookingStatus.Confirmed)
        {
            return RefundEligibility.None;
        }

        var timeUntilSession = sessionStartAtUtc - cancelledAtUtc;
        return timeUntilSession >= FullRefundLeadTime
            ? RefundEligibility.Full
            : RefundEligibility.None;
    }

    public static RefundEligibility CalculateForDoctorCancellation(BookingStatus currentStatus) =>
        currentStatus == BookingStatus.Confirmed
            ? RefundEligibility.Full
            : RefundEligibility.None;
}
