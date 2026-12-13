namespace Nutrition.Domain.Services;

public sealed record CommissionBreakdown(
    decimal GrossAmount,
    decimal CommissionRate,
    decimal CommissionAmount,
    decimal DoctorNetAmount);

public static class CommissionCalculator
{
    public static CommissionBreakdown Calculate(decimal grossAmount, decimal commissionRate)
    {
        if (grossAmount <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(grossAmount), "Gross amount must be greater than zero.");
        }

        if (commissionRate < 0 || commissionRate > 1)
        {
            throw new ArgumentOutOfRangeException(nameof(commissionRate), "Commission rate must be between 0 and 1.");
        }

        var gross = Math.Round(grossAmount, 2, MidpointRounding.AwayFromZero);
        var commission = Math.Round(gross * commissionRate, 2, MidpointRounding.AwayFromZero);
        var doctorNet = gross - commission;

        return new CommissionBreakdown(gross, commissionRate, commission, doctorNet);
    }
}
