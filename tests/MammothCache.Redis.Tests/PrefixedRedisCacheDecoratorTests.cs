using Moq;
using StackExchange.Redis;

namespace MammothCache.Redis.Tests
{
    public class PrefixedRedisCacheDecoratorTests
    {
        private readonly RedisHarness _redis = new();

        [Fact]
        public void Get_UsesTheOverriddenKey()
        {
            _redis.PrefixedCache().Get<Customer>("customer");

            _redis.Database.Verify(x => x.StringGet("app:customer", CommandFlags.None), Times.Once);
        }

        [Fact]
        public async Task GetAsync_UsesTheOverriddenKey()
        {
            await _redis.PrefixedCache().GetAsync<Customer>("customer");

            _redis.Database.Verify(x => x.StringGetAsync("app:customer", CommandFlags.None), Times.Once);
        }

        [Fact]
        public async Task GetRawAsync_UsesTheOverriddenKey()
        {
            await _redis.PrefixedCache().GetRawAsync("customer");

            _redis.Database.Verify(x => x.StringGetAsync("app:customer", CommandFlags.None), Times.Once);
        }

        [Fact]
        public async Task GetRawWithExpiryAsync_UsesTheOverriddenKey()
        {
            await _redis.PrefixedCache().GetRawWithExpiryAsync("customer");

            _redis.Database.Verify(x => x.StringGetWithExpiryAsync("app:customer", CommandFlags.None), Times.Once);
        }

        [Fact]
        public async Task Contains_UsesTheOverriddenKey()
        {
            _redis.PrefixedCache().Contains("customer");
            await _redis.PrefixedCache().ContainsAsync("customer");

            _redis.Database.Verify(x => x.KeyExists("app:customer", CommandFlags.None), Times.Once);
            _redis.Database.Verify(x => x.KeyExistsAsync("app:customer", CommandFlags.None), Times.Once);
        }

        [Fact]
        public async Task Set_UsesTheOverriddenKey()
        {
            _redis.PrefixedCache().Set("customer", 1, null);
            await _redis.PrefixedCache().SetAsync("customer", 1);

            _redis.Database.Verify(x => x.StringSet("app:customer", It.IsAny<RedisValue>(), It.IsAny<TimeSpan?>(), false, When.Always, CommandFlags.None), Times.Once);
            _redis.Database.Verify(x => x.StringSetAsync("app:customer", It.IsAny<RedisValue>(), It.IsAny<TimeSpan?>(), false, When.Always, CommandFlags.None), Times.Once);
        }

        [Fact]
        public async Task SetExpiresAt_UsesTheOverriddenKey()
        {
            _redis.PrefixedCache().Set("customer", 1, DateTimeOffset.UtcNow.AddMinutes(1));
            await _redis.PrefixedCache().SetAsync("customer", 1, DateTimeOffset.UtcNow.AddMinutes(1));

            _redis.Database.Verify(x => x.StringSet("app:customer", It.IsAny<RedisValue>(), It.IsAny<TimeSpan?>(), false, When.Always, CommandFlags.None), Times.Once);
            _redis.Database.Verify(x => x.StringSetAsync("app:customer", It.IsAny<RedisValue>(), It.IsAny<TimeSpan?>(), false, When.Always, CommandFlags.None), Times.Once);
        }

        [Fact]
        public async Task SetExpiresAtInThePast_DeletesTheOverriddenKey()
        {
            _redis.PrefixedCache().Set("customer", 1, DateTimeOffset.UtcNow.AddMinutes(-1));
            await _redis.PrefixedCache().SetAsync("customer", 1, DateTimeOffset.UtcNow.AddMinutes(-1));

            _redis.Database.Verify(x => x.KeyDelete("app:customer", CommandFlags.None), Times.Once);
            _redis.Database.Verify(x => x.KeyDeleteAsync("app:customer", CommandFlags.None), Times.Once);
        }

        [Fact]
        public async Task Remove_UsesTheOverriddenKey()
        {
            _redis.PrefixedCache().Remove("customer");
            await _redis.PrefixedCache().RemoveAsync("customer");

            _redis.Database.Verify(x => x.KeyDelete("app:customer", CommandFlags.None), Times.Once);
            _redis.Database.Verify(x => x.KeyDeleteAsync("app:customer", CommandFlags.None), Times.Once);
        }

        [Fact]
        public async Task RemoveWildcard_MatchesOnTheOverriddenKey()
        {
            Mock<IServer> server = _redis.AddServer(6379);

            await _redis.PrefixedCache().RemoveAsync("customer", exactMatch: false);

            server.Verify(x => x.Keys(It.IsAny<int>(), "app:customer*", It.IsAny<int>(), It.IsAny<long>(), It.IsAny<int>(), It.IsAny<CommandFlags>()), Times.Once);
        }
    
        [Fact]
        public async Task RemoveAsyncMany_UsesTheOverriddenKeys()
        {
            await _redis.PrefixedCache().RemoveAsync(["a", "b"]);

            _redis.Database.Verify(x => x.KeyDeleteAsync(It.Is<RedisKey[]>(keys => keys.Select(k => (string)k!).SequenceEqual(new[] { "app:a", "app:b" })), CommandFlags.None), Times.Once);
        }
    }
}
