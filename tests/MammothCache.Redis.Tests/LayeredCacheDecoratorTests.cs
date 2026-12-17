using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Internal;
using Moq;
using StackExchange.Redis;

namespace MammothCache.Redis.Tests
{
    public class LayeredCacheDecoratorTests
    {
        private readonly RedisHarness _redis = new();
        private readonly ManualClock _clock = new();
        private readonly InMemoryCacheDecorator _memory;
        private Action<RedisChannel, RedisValue>? _onMessage;

        public LayeredCacheDecoratorTests()
        {
            _memory = new InMemoryCacheDecorator(new MemoryCache(new MemoryCacheOptions { Clock = _clock }));
            _redis.Subscriber
                .Setup(x => x.Subscribe(It.IsAny<RedisChannel>(), It.IsAny<Action<RedisChannel, RedisValue>>(), It.IsAny<CommandFlags>()))
                .Callback<RedisChannel, Action<RedisChannel, RedisValue>, CommandFlags>((_, handler, _) => _onMessage = handler);
        }

        private LayeredCacheDecorator Cache() => new(_memory, _redis.Cache());

        private void RedisHolds(string key, string? value, TimeSpan? timeToLive)
        {
            RedisValue stored = value is null ? RedisValue.Null : (RedisValue)value;
            _redis.Database.Setup(x => x.StringGetWithExpiryAsync(key, CommandFlags.None)).ReturnsAsync(new RedisValueWithExpiry(stored, timeToLive));
        }

        private void Receive(string key) => _onMessage!(RedisChannel.Literal(LayeredCacheDecorator.Channel), key);

        [Fact]
        public void Constructor_SubscribesToTheInvalidationChannel()
        {
            Cache();

            _redis.Subscriber.Verify(x => x.Subscribe(It.Is<RedisChannel>(c => c == RedisChannel.Literal("mammothcache:invalidation")), It.IsAny<Action<RedisChannel, RedisValue>>(), CommandFlags.None), Times.Once);
        }

        [Fact]
        public void Constructor_NullArguments_Throw()
        {
            Assert.Throws<ArgumentNullException>(() => new LayeredCacheDecorator(null!, _redis.Cache()));
            Assert.Throws<ArgumentNullException>(() => new LayeredCacheDecorator(_memory, null!));
        }

        [Fact]
        public async Task GetAsync_InMemory_DoesNotAskRedis()
        {
            _memory.Set("customer", new Customer { Name = "Customer 1" });

            Customer? customer = await Cache().GetAsync<Customer>("customer");

            Assert.Equal("Customer 1", customer!.Name);
            _redis.Database.Verify(x => x.StringGetWithExpiryAsync(It.IsAny<RedisKey>(), It.IsAny<CommandFlags>()), Times.Never);
        }

        [Fact]
        public async Task GetAsync_OnlyInRedis_ReturnsItAndKeepsACopyThatExpiresWithRedis()
        {
            RedisHolds("customer", "{\"Name\":\"Customer 1\"}", TimeSpan.FromSeconds(30));
            _clock.UtcNow = DateTimeOffset.UtcNow;

            Customer? customer = await Cache().GetAsync<Customer>("customer");

            Assert.Equal("Customer 1", customer!.Name);
            Assert.True(_memory.Contains("customer"));
            _clock.UtcNow = _clock.UtcNow.AddSeconds(31);
            Assert.False(_memory.Contains("customer"));
        }

        [Fact]
        public async Task GetAsync_OnlyInRedisWithoutTimeToLive_KeepsACopy()
        {
            RedisHolds("customer", "{\"Name\":\"Customer 1\"}", null);

            await Cache().GetAsync<Customer>("customer");
            _clock.UtcNow = _clock.UtcNow.AddDays(30);

            Assert.True(_memory.Contains("customer"));
        }

        [Fact]
        public async Task GetAsync_SecondRead_IsServedFromMemory()
        {
            RedisHolds("customer", "{\"Name\":\"Customer 1\"}", TimeSpan.FromMinutes(1));
            _clock.UtcNow = DateTimeOffset.UtcNow;
            LayeredCacheDecorator cache = Cache();

            await cache.GetAsync<Customer>("customer");
            await cache.GetAsync<Customer>("customer");

            _redis.Database.Verify(x => x.StringGetWithExpiryAsync("customer", CommandFlags.None), Times.Once);
        }

        [Fact]
        public async Task GetAsync_Nowhere_ReturnsDefaultAndKeepsNothing()
        {
            RedisHolds("customer", null, null);

            Assert.Null(await Cache().GetAsync<Customer>("customer"));
            Assert.False(_memory.Contains("customer"));
        }

        [Fact]
        public void Get_InMemory_DoesNotAskRedis()
        {
            _memory.Set("number", 42);

            Assert.Equal(42, Cache().Get<int>("number"));
            _redis.Database.Verify(x => x.StringGet(It.IsAny<RedisKey>(), It.IsAny<CommandFlags>()), Times.Never);
        }

        [Fact]
        public void Get_NotInMemory_ReadsRedis()
        {
            _redis.Database.Setup(x => x.StringGet("number", CommandFlags.None)).Returns("42");

            Assert.Equal(42, Cache().Get<int>("number"));
        }

        [Fact]
        public async Task Contains_InMemoryOrRedis()
        {
            _memory.Set("in-memory", 1);
            _redis.Database.Setup(x => x.KeyExists("in-redis", CommandFlags.None)).Returns(true);
            _redis.Database.Setup(x => x.KeyExistsAsync("in-redis", CommandFlags.None)).ReturnsAsync(true);
            LayeredCacheDecorator cache = Cache();

            Assert.True(cache.Contains("in-memory"));
            Assert.True(cache.Contains("in-redis"));
            Assert.False(cache.Contains("nowhere"));
            Assert.True(await cache.ContainsAsync("in-memory"));
            Assert.True(await cache.ContainsAsync("in-redis"));
            Assert.False(await cache.ContainsAsync("nowhere"));
        }

        [Fact]
        public async Task SetAsync_ExpiresAt_WritesBothAndTellsTheOtherServers()
        {
            _clock.UtcNow = DateTimeOffset.UtcNow;
            DateTimeOffset expiresAt = _clock.UtcNow.AddSeconds(30);

            await Cache().SetAsync("customer", new Customer { Name = "Customer 1" }, expiresAt);

            Assert.True(_memory.Contains("customer"));
            _redis.Database.Verify(x => x.StringSetAsync("customer", "{\"Name\":\"Customer 1\"}", It.Is<TimeSpan?>(t => t > TimeSpan.FromSeconds(25)), false, When.Always, CommandFlags.None), Times.Once);
            _redis.Subscriber.Verify(x => x.PublishAsync(It.Is<RedisChannel>(c => c == RedisChannel.Literal(LayeredCacheDecorator.Channel)), "customer", CommandFlags.None), Times.Once);
            _clock.UtcNow = _clock.UtcNow.AddSeconds(31);
            Assert.False(_memory.Contains("customer"));
        }

        [Fact]
        public async Task SetAsync_Expiry_MemoryCopyDoesNotSlidePastRedis()
        {
            _clock.UtcNow = DateTimeOffset.UtcNow;

            await Cache().SetAsync("customer", 1, TimeSpan.FromSeconds(30));
            for (int i = 0; i < 4; i++)
            {
                _clock.UtcNow = _clock.UtcNow.AddSeconds(10);
                _memory.Get<int>("customer");
            }

            Assert.False(_memory.Contains("customer"));
            _redis.Database.Verify(x => x.StringSetAsync("customer", "1", It.Is<TimeSpan?>(t => t > TimeSpan.FromSeconds(25) && t <= TimeSpan.FromSeconds(30)), false, When.Always, CommandFlags.None), Times.Once);
        }

        [Fact]
        public async Task SetAsync_NoExpiry_WritesBothWithoutExpiry()
        {
            await Cache().SetAsync("customer", 1);
            _clock.UtcNow = _clock.UtcNow.AddDays(30);

            Assert.True(_memory.Contains("customer"));
            _redis.Database.Verify(x => x.StringSetAsync("customer", "1", null, false, When.Always, CommandFlags.None), Times.Once);
            _redis.Subscriber.Verify(x => x.PublishAsync(It.IsAny<RedisChannel>(), "customer", CommandFlags.None), Times.Once);
        }

        [Fact]
        public void Set_Sync_WritesBothAndTellsTheOtherServers()
        {
            Cache().Set("customer", 1, DateTimeOffset.UtcNow.AddMinutes(1));
            Cache().Set("order", 2);

            _redis.Subscriber.Verify(x => x.PublishAsync(It.IsAny<RedisChannel>(), "customer", CommandFlags.None), Times.Once);
            _redis.Subscriber.Verify(x => x.PublishAsync(It.IsAny<RedisChannel>(), "order", CommandFlags.None), Times.Once);
        }

        [Fact]
        public async Task RemoveAsync_RemovesBothAndTellsTheOtherServers()
        {
            _memory.Set("customer", 1);

            await Cache().RemoveAsync("customer");

            Assert.False(_memory.Contains("customer"));
            _redis.Database.Verify(x => x.KeyDeleteAsync("customer", CommandFlags.None), Times.Once);
            _redis.Subscriber.Verify(x => x.PublishAsync(It.IsAny<RedisChannel>(), "customer", CommandFlags.None), Times.Once);
        }

        [Fact]
        public void Remove_Sync_RemovesBoth()
        {
            _memory.Set("customer", 1);

            Cache().Remove("customer");

            Assert.False(_memory.Contains("customer"));
            _redis.Database.Verify(x => x.KeyDeleteAsync("customer", CommandFlags.None), Times.Once);
        }

        [Fact]
        public async Task RemoveAsync_ByPrefix_IsNotSupported()
        {
            _memory.Set("customer:1", 1);

            await Assert.ThrowsAsync<NotSupportedException>(() => Cache().RemoveAsync("customer:", exactMatch: false));
            Assert.True(_memory.Contains("customer:1"));
            _redis.Database.Verify(x => x.KeyDeleteAsync(It.IsAny<RedisKey>(), It.IsAny<CommandFlags>()), Times.Never);
        }

        [Fact]
        public async Task RemoveAsync_Many_RemovesEachEverywhereAndTellsTheOtherServers()
        {
            _memory.Set("a", 1);
            _memory.Set("b", 2);

            await Cache().RemoveAsync(["a", "b"]);

            Assert.False(_memory.Contains("a"));
            Assert.False(_memory.Contains("b"));
            _redis.Database.Verify(x => x.KeyDeleteAsync(It.Is<RedisKey[]>(keys => keys.Length == 2), CommandFlags.None), Times.Once);
            _redis.Subscriber.Verify(x => x.PublishAsync(It.IsAny<RedisChannel>(), "a", CommandFlags.None), Times.Once);
            _redis.Subscriber.Verify(x => x.PublishAsync(It.IsAny<RedisChannel>(), "b", CommandFlags.None), Times.Once);
        }

        [Fact]
        public void Message_KeyChangedElsewhere_ReplacesTheMemoryCopyWithRedisAndItsExpiry()
        {
            _clock.UtcNow = DateTimeOffset.UtcNow;
            _memory.Set("customer", new Customer { Name = "Old" });
            RedisHolds("customer", "{\"Name\":\"New\"}", TimeSpan.FromSeconds(30));
            Cache();

            Receive("customer");

            Assert.Equal("New", _memory.Get<Customer>("customer")!.Name);
            _clock.UtcNow = _clock.UtcNow.AddSeconds(31);
            Assert.False(_memory.Contains("customer"));
        }

        [Fact]
        public void Message_KeyRemovedElsewhere_DropsTheMemoryCopy()
        {
            _memory.Set("customer", 1);
            RedisHolds("customer", null, null);
            Cache();

            Receive("customer");

            Assert.False(_memory.Contains("customer"));
        }

        [Fact]
        public void Message_RedisUnreachable_DropsTheMemoryCopy()
        {
            _memory.Set("customer", 1);
            _redis.Database.Setup(x => x.StringGetWithExpiryAsync("customer", CommandFlags.None)).ThrowsAsync(new RedisConnectionException(ConnectionFailureType.UnableToConnect, "down"));
            Cache();

            Receive("customer");

            Assert.False(_memory.Contains("customer"));
        }

        [Fact]
        public void Message_KeyNotInMemory_KeepsWhatRedisHolds()
        {
            RedisHolds("customer", "1", null);
            Cache();

            Receive("customer");

            Assert.Equal(1, _memory.Get<int>("customer"));
        }

        [Fact]
        public void Message_OtherKeys_AreLeftAlone()
        {
            _memory.Set("order", 2);
            RedisHolds("customer", null, null);
            Cache();

            Receive("customer");

            Assert.True(_memory.Contains("order"));
        }

        private sealed class ManualClock : ISystemClock
        {
            public DateTimeOffset UtcNow { get; set; } = new(2026, 12, 17, 9, 0, 0, TimeSpan.Zero);
        }
    }
}
