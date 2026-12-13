using Nutrition.Application.Common.Interfaces;

namespace Nutrition.Infrastructure.Time;

public sealed class SystemClock : IClock
{
    public DateTime UtcNow => DateTime.UtcNow;
}
