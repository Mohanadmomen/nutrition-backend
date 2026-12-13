using Nutrition.Domain.Enums;
using Nutrition.Domain.Services;
using Xunit;

namespace Nutrition.UnitTests.Domain;

public sealed class CommissionAndRefundCalculatorTests
{
    [Theory]
    [InlineData(450.00, 0.15, 67.50, 382.50)]
    [InlineData(333.33, 0.15, 50.00, 283.33)]
    [InlineData(500.00, 0.00, 0.00, 500.00)]
    public void CommissionCalculator_SplitsExactDecimalAmounts(
        decimal gross,
        decimal rate,
        decimal expectedCommission,
        decimal expectedNet)
    {
        var result = CommissionCalculator.Calculate(gross, rate);

        Assert.Equal(expectedCommission, result.CommissionAmount);
        Assert.Equal(expectedNet, result.DoctorNetAmount);
        Assert.Equal(result.GrossAmount, result.CommissionAmount + result.DoctorNetAmount);
    }

    [Fact]
    public void RefundCalculator_Patient24HoursOrMore_GetsFullRefund()
    {
        var sessionStart = new DateTime(2026, 12, 20, 14, 0, 0, DateTimeKind.Utc);
        var exactly24HoursBefore = sessionStart.AddHours(-24);
        var lessThan24HoursBefore = sessionStart.AddHours(-23).AddMinutes(-59);

        Assert.Equal(
            RefundEligibility.Full,
            RefundCalculator.CalculateForPatientCancellation(BookingStatus.Confirmed, sessionStart, exactly24HoursBefore));

        Assert.Equal(
            RefundEligibility.None,
            RefundCalculator.CalculateForPatientCancellation(BookingStatus.Confirmed, sessionStart, lessThan24HoursBefore));

        Assert.Equal(
            RefundEligibility.None,
            RefundCalculator.CalculateForPatientCancellation(BookingStatus.Held, sessionStart, exactly24HoursBefore));
    }

    [Fact]
    public void RefundCalculator_DoctorCancelsConfirmed_AlwaysFullRefund()
    {
        Assert.Equal(
            RefundEligibility.Full,
            RefundCalculator.CalculateForDoctorCancellation(BookingStatus.Confirmed));
    }

    [Fact]
    public void PaymentReferenceNormalizer_StripsFormattingAndUppercases()
    {
        Assert.Equal("IPN99887766", PaymentReferenceNormalizer.Normalize(" ipn-9988 77_66 "));
    }
}
