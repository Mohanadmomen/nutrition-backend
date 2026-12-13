namespace Nutrition.Domain.Enums;

public enum LedgerEntryType : byte
{
    PaymentReceived = 1,
    CommissionEarned = 2,
    DoctorPayable = 3,
    DoctorPayoutPaid = 4,
    RefundDue = 5,
    RefundPaid = 6
}
