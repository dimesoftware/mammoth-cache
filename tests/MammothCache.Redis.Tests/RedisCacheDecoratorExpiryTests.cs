using Moq;
using StackExchange.Redis;

namespace MammothCache.Redis.Tests
{
    public class RedisCacheDecoratorExpiryTests
    {
        private readonly RedisHarness _redis = new();

        private static bool IsAbout(TimeSpan? actual, TimeSpan expected)
            => actual > expected - TimeSpan.FromSeconds(5) && actual <= expected;

        [Fact]
        public async Task SetAsync_ExpiresAt_StoresWithTheTimeLeft()
        {
            await _redis.Cache().SetAsync("customers", "value", DateTimeOffset.UtcNow.AddSeconds(30));

            _redis.Database.Verify(x => x.StringSetAsync("customers", "\"value\"", It.Is<TimeSpan?>(t => IsAbout(t, TimeSpan.FromSeconds(30))), false, When.Always, CommandFlags.None), Times.Once);
        }

        [Fact]
        public void Set_ExpiresAt_StoresWithTheTimeLeft()
        {
            _redis.Cache().Set("customers", "value", DateTimeOffset.UtcNow.AddMinutes(10));

            _redis.Database.Verify(x => x.StringSet("customers", "\"value\"", It.Is<TimeSpan?>(t => IsAbout(t, TimeSpan.FromMinutes(10))), false, When.Always, CommandFlags.None), Times.Once);
        }

        [Fact]
        public async Task SetAsync_ExpiresAtFarAhead_StoresWithTheTimeLeft()
        {
            await _redis.Cache().SetAsync("customers", "value", DateTimeOffset.UtcNow.AddDays(30));

            _redis.Database.Verify(x => x.StringSetAsync("customers", It.IsAny<RedisValue>(), It.Is<TimeSpan?>(t => IsAbout(t, TimeSpan.FromDays(30))), false, When.Always, CommandFlags.None), Times.Once);
        }

        [Fact]
        public async Task SetAsync_ExpiresAtInAnotherOffset_UsesTheSameMoment()
        {
            DateTimeOffset inTokyo = DateTimeOffset.UtcNow.AddSeconds(60).ToOffset(TimeSpan.FromHours(9));

            await _redis.Cache().SetAsync("customers", "value", inTokyo);

            _redis.Database.Verify(x => x.StringSetAsync("customers", It.IsAny<RedisValue>(), It.Is<TimeSpan?>(t => IsAbout(t, TimeSpan.FromSeconds(60))), false, When.Always, CommandFlags.None), Times.Once);
        }

        [Theory]
        [InlineData(-1)]
        [InlineData(-3600)]
        public async Task SetAsync_ExpiresAtInThePast_DeletesTheKey(int seconds)
        {
            await _redis.Cache().SetAsync("customers", "value", DateTimeOffset.UtcNow.AddSeconds(seconds));

            _redis.Database.Verify(x => x.KeyDeleteAsync("customers", CommandFlags.None), Times.Once);
            _redis.Database.Verify(x => x.StringSetAsync(It.IsAny<RedisKey>(), It.IsAny<RedisValue>(), It.IsAny<TimeSpan?>(), It.IsAny<bool>(), It.IsAny<When>(), It.IsAny<CommandFlags>()), Times.Never);
        }

        [Fact]
        public void Set_ExpiresAtInThePast_DeletesTheKey()
        {
            _redis.Cache().Set("customers", "value", DateTimeOffset.UtcNow.AddSeconds(-1));

            _redis.Database.Verify(x => x.KeyDelete("customers", CommandFlags.None), Times.Once);
            _redis.Database.Verify(x => x.StringSet(It.IsAny<RedisKey>(), It.IsAny<RedisValue>(), It.IsAny<TimeSpan?>(), It.IsAny<bool>(), It.IsAny<When>(), It.IsAny<CommandFlags>()), Times.Never);
        }

        [Fact]
        public async Task SetAsync_ExpiresAtMinValue_DeletesTheKey()
        {
            await _redis.Cache().SetAsync("customers", "value", DateTimeOffset.MinValue);

            _redis.Database.Verify(x => x.KeyDeleteAsync("customers", CommandFlags.None), Times.Once);
        }

        [Fact]
        public async Task GetRawWithExpiryAsync_KeyWithTimeToLive_ReturnsWhenItExpires()
        {
            _redis.Database.Setup(x => x.StringGetWithExpiryAsync("customers", CommandFlags.None)).ReturnsAsync(new RedisValueWithExpiry("[]", TimeSpan.FromSeconds(30)));

            RawCacheEntry entry = await _redis.Cache().GetRawWithExpiryAsync("customers");

            Assert.Equal("[]", entry.Value);
            Assert.InRange(entry.ExpiresAt!.Value, DateTimeOffset.UtcNow.AddSeconds(25), DateTimeOffset.UtcNow.AddSeconds(30));
        }

        [Fact]
        public async Task GetRawWithExpiryAsync_ExpiresAtIsInUtc()
        {
            _redis.Database.Setup(x => x.StringGetWithExpiryAsync("customers", CommandFlags.None)).ReturnsAsync(new RedisValueWithExpiry("[]", TimeSpan.FromSeconds(30)));

            RawCacheEntry entry = await _redis.Cache().GetRawWithExpiryAsync("customers");

            Assert.Equal(TimeSpan.Zero, entry.ExpiresAt!.Value.Offset);
        }

        [Fact]
        public async Task GetRawWithExpiryAsync_KeyWithoutTimeToLive_ReturnsNoExpiry()
        {
            _redis.Database.Setup(x => x.StringGetWithExpiryAsync("customers", CommandFlags.None)).ReturnsAsync(new RedisValueWithExpiry("[]", null));

            RawCacheEntry entry = await _redis.Cache().GetRawWithExpiryAsync("customers");

            Assert.Equal("[]", entry.Value);
            Assert.Null(entry.ExpiresAt);
        }

        [Fact]
        public async Task GetRawWithExpiryAsync_NoKey_ReturnsNoValueAndNoExpiry()
        {
            _redis.Database.Setup(x => x.StringGetWithExpiryAsync("customers", CommandFlags.None)).ReturnsAsync(new RedisValueWithExpiry(RedisValue.Null, null));

            RawCacheEntry entry = await _redis.Cache().GetRawWithExpiryAsync("customers");

            Assert.Null(entry.Value);
            Assert.Null(entry.ExpiresAt);
        }

        [Fact]
        public async Task GetRawWithExpiryAsync_EmptyValue_ReturnsEmptyNotNull()
        {
            _redis.Database.Setup(x => x.StringGetWithExpiryAsync("customers", CommandFlags.None)).ReturnsAsync(new RedisValueWithExpiry(RedisValue.EmptyString, null));

            RawCacheEntry entry = await _redis.Cache().GetRawWithExpiryAsync("customers");

            Assert.Equal("", entry.Value);
        }

        [Fact]
        public async Task GetRawWithExpiryAsync_ReturnsTheTextUnchanged()
        {
            const string json = "{ \"Name\" : \"Customer 1\" }";
            _redis.Database.Setup(x => x.StringGetWithExpiryAsync("customer", CommandFlags.None)).ReturnsAsync(new RedisValueWithExpiry(json, null));

            Assert.Equal(json, (await _redis.Cache().GetRawWithExpiryAsync("customer")).Value);
        }

        [Fact]
        public void RawCacheEntry_IsComparedByValue()
        {
            DateTimeOffset at = DateTimeOffset.UtcNow;

            Assert.Equal(new RawCacheEntry("[]", at), new RawCacheEntry("[]", at));
            Assert.NotEqual(new RawCacheEntry("[]", at), new RawCacheEntry("[]", null));
        }
    }
}
