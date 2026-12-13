namespace Nutrition.Domain.Enums;

public enum BookingStatus : byte
{
    Held = 0,
    AwaitingReview = 1,
    Confirmed = 2,
    Completed = 3,
    Cancelled = 4,
    Rejected = 5,
    Expired = 6
}
