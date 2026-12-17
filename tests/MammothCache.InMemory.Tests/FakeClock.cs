using Microsoft.Extensions.Internal;

namespace MammothCache.InMemory.Tests
{
    public sealed class FakeClock : ISystemClock
    {
        public DateTimeOffset UtcNow { get; set; } = new(2026, 12, 17, 9, 0, 0, TimeSpan.Zero);

        public void Advance(TimeSpan by) => UtcNow = UtcNow.Add(by);
    }
}
