using Microsoft.Extensions.Caching.Memory;

namespace MammothCache.InMemory.Tests
{
    public class InMemoryCacheDecoratorExpiryTests
    {
        private readonly FakeClock _clock = new();
        private readonly InMemoryCacheDecorator _cache;

        public InMemoryCacheDecoratorExpiryTests()
        {
            _cache = new InMemoryCacheDecorator(new MemoryCache(new MemoryCacheOptions { Clock = _clock }));
        }

        [Fact]
        public void Set_NoExpiry_IsKeptIndefinitely()
        {
            _cache.Set("customer", new Customer { Name = "Customer 1" });

            _clock.Advance(TimeSpan.FromDays(3650));

            Assert.Equal("Customer 1", _cache.Get<Customer>("customer")!.Name);
        }

        [Fact]
        public void Set_Expiry_ExpiresWhenNotReadForThatLong()
        {
            _cache.Set("customer", new Customer { Name = "Customer 1" }, TimeSpan.FromSeconds(30));

            _clock.Advance(TimeSpan.FromSeconds(31));

            Assert.False(_cache.Contains("customer"));
        }

        [Fact]
        public void Set_Expiry_IsKeptJustBeforeIt()
        {
            _cache.Set("customer", new Customer { Name = "Customer 1" }, TimeSpan.FromSeconds(30));

            _clock.Advance(TimeSpan.FromSeconds(29));

            Assert.True(_cache.Contains("customer"));
        }

        [Fact]
        public async Task SetAsync_Expiry_SlidesWhileRead()
        {
            await _cache.SetAsync("customers", new List<Customer> { new() { Name = "Customer 1" } }, TimeSpan.FromSeconds(30));

            for (int i = 0; i < 10; i++)
            {
                _clock.Advance(TimeSpan.FromSeconds(20));
                Assert.NotNull(await _cache.GetAsync<List<Customer>>("customers"));
            }
        }

        [Fact]
        public async Task SetAsync_ExpiresAt_ExpiresAtThatMomentWhileRead()
        {
            await _cache.SetAsync("customers", new List<Customer> { new() { Name = "Customer 1" } }, _clock.UtcNow.AddSeconds(30));

            _clock.Advance(TimeSpan.FromSeconds(20));
            Assert.NotNull(await _cache.GetAsync<List<Customer>>("customers"));

            _clock.Advance(TimeSpan.FromSeconds(20));
            Assert.Null(await _cache.GetAsync<List<Customer>>("customers"));
        }

        [Fact]
        public void Set_ExpiresAt_ContainsIsFalseAfterIt()
        {
            _cache.Set("customer", new Customer { Name = "Customer 1" }, _clock.UtcNow.AddMinutes(5));

            _clock.Advance(TimeSpan.FromMinutes(5).Add(TimeSpan.FromTicks(1)));

            Assert.False(_cache.Contains("customer"));
        }

        [Fact]
        public void Set_ExpiresAt_ReadsDoNotExtendIt()
        {
            _cache.Set("customer", new Customer { Name = "Customer 1" }, _clock.UtcNow.AddSeconds(30));

            for (int i = 0; i < 29; i++)
            {
                _clock.Advance(TimeSpan.FromSeconds(1));
                _cache.Get<Customer>("customer");
            }

            _clock.Advance(TimeSpan.FromSeconds(2));

            Assert.False(_cache.Contains("customer"));
        }

        [Fact]
        public void Set_ExpiresAtInThePast_IsNotKept()
        {
            _cache.Set("customers", new List<Customer> { new() { Name = "Customer 1" } }, _clock.UtcNow.AddSeconds(-1));

            Assert.False(_cache.Contains("customers"));
        }

        [Fact]
        public void Set_ExpiresAtInThePast_ReplacesAndDropsTheEarlierEntry()
        {
            _cache.Set("customer", new Customer { Name = "Customer 1" });

            _cache.Set("customer", new Customer { Name = "Customer 2" }, _clock.UtcNow.AddSeconds(-1));

            Assert.False(_cache.Contains("customer"));
        }

        [Fact]
        public void Set_ExpiresAtInAnotherOffset_UsesTheSameMoment()
        {
            DateTimeOffset inBrussels = _clock.UtcNow.AddSeconds(30).ToOffset(TimeSpan.FromHours(1));
            _cache.Set("customer", new Customer { Name = "Customer 1" }, inBrussels);

            _clock.Advance(TimeSpan.FromSeconds(29));
            Assert.True(_cache.Contains("customer"));

            _clock.Advance(TimeSpan.FromSeconds(2));
            Assert.False(_cache.Contains("customer"));
        }

        [Fact]
        public void Set_SlidingThenAbsolute_LastWriteDecides()
        {
            _cache.Set("customer", new Customer { Name = "Customer 1" }, TimeSpan.FromSeconds(30));
            _cache.Set("customer", new Customer { Name = "Customer 2" }, _clock.UtcNow.AddSeconds(10));

            _clock.Advance(TimeSpan.FromSeconds(11));

            Assert.False(_cache.Contains("customer"));
        }

        [Fact]
        public void Set_AbsoluteThenNoExpiry_LastWriteDecides()
        {
            _cache.Set("customer", new Customer { Name = "Customer 1" }, _clock.UtcNow.AddSeconds(10));
            _cache.Set("customer", new Customer { Name = "Customer 2" });

            _clock.Advance(TimeSpan.FromDays(1));

            Assert.Equal("Customer 2", _cache.Get<Customer>("customer")!.Name);
        }

        [Fact]
        public void SetRaw_Expiry_SlidesWhileRead()
        {
            _cache.SetRaw("customer", "{\"Name\":\"Customer 1\"}", TimeSpan.FromSeconds(30));

            _clock.Advance(TimeSpan.FromSeconds(20));
            Assert.True(_cache.Contains("customer"));
            _clock.Advance(TimeSpan.FromSeconds(20));

            Assert.True(_cache.Contains("customer"));
        }

        [Fact]
        public void SetRaw_ExpiresAt_ExpiresAtThatMoment()
        {
            _cache.SetRaw("customers", "[{\"Name\":\"Customer 1\"}]", _clock.UtcNow.AddSeconds(30));

            _clock.Advance(TimeSpan.FromSeconds(31));

            Assert.False(_cache.Contains("customers"));
        }

        [Fact]
        public void SetRaw_ExpiresAtInThePast_IsNotKept()
        {
            _cache.SetRaw("customers", "[]", _clock.UtcNow.AddSeconds(-1));

            Assert.False(_cache.Contains("customers"));
        }

        [Fact]
        public void SetRaw_NoExpiry_IsKeptIndefinitely()
        {
            _cache.SetRaw("customers", "[]");

            _clock.Advance(TimeSpan.FromDays(3650));

            Assert.True(_cache.Contains("customers"));
        }

        [Fact]
        public void Set_ExpiresAt_OtherKeysUnaffected()
        {
            _cache.Set("short", 1, _clock.UtcNow.AddSeconds(5));
            _cache.Set("long", 2, _clock.UtcNow.AddMinutes(5));

            _clock.Advance(TimeSpan.FromSeconds(6));

            Assert.False(_cache.Contains("short"));
            Assert.Equal(2, _cache.Get<int>("long"));
        }
    }
}
