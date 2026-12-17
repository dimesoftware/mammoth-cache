using StackExchange.Redis;

namespace MammothCache.Redis.Tests
{
    [Trait("Category", "Integration")]
    public sealed class RedisCacheDecoratorIntegrationTests : IClassFixture<RedisFixture>, IAsyncLifetime
    {
        private readonly RedisFixture _redis;
        private readonly RedisCacheDecorator _cache;
        private readonly string _prefix = $"mammothcache-tests:{Guid.NewGuid():N}:";

        public RedisCacheDecoratorIntegrationTests(RedisFixture redis)
        {
            _redis = redis;
            _cache = new RedisCacheDecorator(redis.Redis);
        }

        private string Key(string name) => _prefix + name;

        public Task InitializeAsync() => Task.CompletedTask;

        public async Task DisposeAsync()
        {
            foreach (System.Net.EndPoint endpoint in _redis.Redis.GetEndPoints())
                foreach (RedisKey key in _redis.Redis.GetServer(endpoint).Keys(pattern: "*" + _prefix + "*"))
                    await _redis.Database.KeyDeleteAsync(key);
        }

        [Fact]
        public async Task SetAsync_ThenGetAsync_RoundTrips()
        {
            await _cache.SetAsync(Key("customers"), new List<Customer> { new() { Name = "Customer 1" }, new() { Name = "Customer 2" } });

            List<Customer>? customers = await _cache.GetAsync<List<Customer>>(Key("customers"));

            Assert.Equal(["Customer 1", "Customer 2"], customers!.Select(x => x.Name));
        }

        [Fact]
        public void Set_ThenGet_RoundTrips()
        {
            _cache.Set(Key("number"), 42, null);

            Assert.Equal(42, _cache.Get<int>(Key("number")));
        }

        [Fact]
        public async Task GetAsync_Missing_ReturnsDefault()
        {
            Assert.Null(await _cache.GetAsync<Customer>(Key("missing")));
        }

        [Fact]
        public async Task SetAsync_StoresCompactJsonWithoutNulls()
        {
            await _cache.SetAsync(Key("customer"), new Customer { Name = "Customer 1" });

            Assert.Equal("{\"Name\":\"Customer 1\"}", (string?)await _redis.Database.StringGetAsync(Key("customer")));
        }

        [Fact]
        public async Task SetAsync_NoExpiry_HasNoTimeToLive()
        {
            await _cache.SetAsync(Key("customer"), 1);

            Assert.Null(await _redis.Database.KeyTimeToLiveAsync(Key("customer")));
        }

        [Fact]
        public async Task SetAsync_Expiry_SetsTheTimeToLive()
        {
            await _cache.SetAsync(Key("customer"), 1, TimeSpan.FromMinutes(5));

            TimeSpan? ttl = await _redis.Database.KeyTimeToLiveAsync(Key("customer"));
            Assert.InRange(ttl!.Value, TimeSpan.FromMinutes(4), TimeSpan.FromMinutes(5));
        }

        [Fact]
        public async Task SetAsync_ExpiresAt_SetsTheTimeLeftAsTimeToLive()
        {
            await _cache.SetAsync(Key("customer"), 1, DateTimeOffset.UtcNow.AddSeconds(90));

            TimeSpan? ttl = await _redis.Database.KeyTimeToLiveAsync(Key("customer"));
            Assert.InRange(ttl!.Value, TimeSpan.FromSeconds(80), TimeSpan.FromSeconds(90));
        }

        [Fact]
        public async Task SetAsync_ExpiresAt_IsGoneAfterThatMoment()
        {
            await _cache.SetAsync(Key("customer"), 1, DateTimeOffset.UtcNow.AddMilliseconds(1200));
            Assert.True(await _cache.ContainsAsync(Key("customer")));

            await Task.Delay(1800);

            Assert.False(await _cache.ContainsAsync(Key("customer")));
        }

        [Fact]
        public async Task SetAsync_ExpiresAt_ReadsDoNotExtendIt()
        {
            await _cache.SetAsync(Key("customer"), 1, DateTimeOffset.UtcNow.AddSeconds(60));
            TimeSpan? before = await _redis.Database.KeyTimeToLiveAsync(Key("customer"));

            for (int i = 0; i < 5; i++)
                await _cache.GetAsync<int>(Key("customer"));

            TimeSpan? after = await _redis.Database.KeyTimeToLiveAsync(Key("customer"));
            Assert.True(after <= before);
        }

        [Fact]
        public async Task SetAsync_ExpiresAtInThePast_RemovesAnExistingEntry()
        {
            await _cache.SetAsync(Key("customer"), 1);

            await _cache.SetAsync(Key("customer"), 2, DateTimeOffset.UtcNow.AddSeconds(-1));

            Assert.False(await _cache.ContainsAsync(Key("customer")));
        }

        [Fact]
        public void Set_ExpiresAtInThePast_RemovesAnExistingEntry()
        {
            _cache.Set(Key("customer"), 1, null);

            _cache.Set(Key("customer"), 2, DateTimeOffset.UtcNow.AddSeconds(-1));

            Assert.False(_cache.Contains(Key("customer")));
        }

        [Fact]
        public async Task SetAsync_Overwrite_ReplacesTheTimeToLive()
        {
            await _cache.SetAsync(Key("customer"), 1, TimeSpan.FromMinutes(5));

            await _cache.SetAsync(Key("customer"), 2);

            Assert.Null(await _redis.Database.KeyTimeToLiveAsync(Key("customer")));
            Assert.Equal(2, await _cache.GetAsync<int>(Key("customer")));
        }

        [Fact]
        public async Task GetRawAsync_ReturnsTheStoredJson()
        {
            await _cache.SetAsync(Key("customer"), new Customer { Name = "Customer 1" });

            Assert.Equal("{\"Name\":\"Customer 1\"}", await _cache.GetRawAsync(Key("customer")));
        }

        [Fact]
        public async Task GetRawWithExpiryAsync_KeyWithTimeToLive_ReturnsValueAndMoment()
        {
            DateTimeOffset expiresAt = DateTimeOffset.UtcNow.AddSeconds(120);
            await _cache.SetAsync(Key("customer"), new Customer { Name = "Customer 1" }, expiresAt);

            RawCacheEntry entry = await _cache.GetRawWithExpiryAsync(Key("customer"));

            Assert.Equal("{\"Name\":\"Customer 1\"}", entry.Value);
            Assert.InRange(entry.ExpiresAt!.Value, expiresAt.AddSeconds(-5), expiresAt.AddSeconds(1));
        }

        [Fact]
        public async Task GetRawWithExpiryAsync_KeyWithoutTimeToLive_ReturnsNoMoment()
        {
            await _cache.SetAsync(Key("customer"), 1);

            RawCacheEntry entry = await _cache.GetRawWithExpiryAsync(Key("customer"));

            Assert.Equal("1", entry.Value);
            Assert.Null(entry.ExpiresAt);
        }

        [Fact]
        public async Task GetRawWithExpiryAsync_Missing_ReturnsNoValue()
        {
            RawCacheEntry entry = await _cache.GetRawWithExpiryAsync(Key("missing"));

            Assert.Null(entry.Value);
            Assert.Null(entry.ExpiresAt);
        }

        [Fact]
        public async Task Contains_ReflectsTheKey()
        {
            await _cache.SetAsync(Key("customer"), 1);

            Assert.True(_cache.Contains(Key("customer")));
            Assert.True(await _cache.ContainsAsync(Key("customer")));
            Assert.False(await _cache.ContainsAsync(Key("missing")));
        }

        [Fact]
        public async Task RemoveAsync_Exact_RemovesOnlyThatKey()
        {
            await _cache.SetAsync(Key("customer"), 1);
            await _cache.SetAsync(Key("customers"), 2);

            await _cache.RemoveAsync(Key("customer"));

            Assert.False(await _cache.ContainsAsync(Key("customer")));
            Assert.True(await _cache.ContainsAsync(Key("customers")));
        }

        [Fact]
        public void Remove_Exact_RemovesTheKey()
        {
            _cache.Set(Key("customer"), 1, null);

            _cache.Remove(Key("customer"));

            Assert.False(_cache.Contains(Key("customer")));
        }

        [Fact]
        public async Task RemoveAsync_Wildcard_RemovesEveryKeyWithThePrefix()
        {
            await _cache.SetAsync(Key("customer:1"), 1);
            await _cache.SetAsync(Key("customer:2"), 2);
            await _cache.SetAsync(Key("order:1"), 3);

            await _cache.RemoveAsync(Key("customer:"), exactMatch: false);

            Assert.False(await _cache.ContainsAsync(Key("customer:1")));
            Assert.False(await _cache.ContainsAsync(Key("customer:2")));
            Assert.True(await _cache.ContainsAsync(Key("order:1")));
        }

        [Fact]
        public void Remove_Wildcard_RemovesEveryKeyWithThePrefix()
        {
            _cache.Set(Key("customer:1"), 1, null);
            _cache.Set(Key("order:1"), 2, null);

            _cache.Remove(Key("customer:"), exactMatch: false);

            Assert.False(_cache.Contains(Key("customer:1")));
            Assert.True(_cache.Contains(Key("order:1")));
        }

        [Fact]
        public async Task RemoveAsync_WildcardWithGlobCharacters_RemovesOnlyTheLiteralPrefix()
        {
            await _cache.SetAsync(Key("a*b:1"), 1);
            await _cache.SetAsync(Key("axb:1"), 2);
            await _cache.SetAsync(Key("a?b:1"), 3);
            await _cache.SetAsync(Key("a[x]b:1"), 4);

            await _cache.RemoveAsync(Key("a*b:"), exactMatch: false);
            await _cache.RemoveAsync(Key("a[x]b:"), exactMatch: false);

            Assert.False(await _cache.ContainsAsync(Key("a*b:1")));
            Assert.True(await _cache.ContainsAsync(Key("axb:1")));
            Assert.True(await _cache.ContainsAsync(Key("a?b:1")));
            Assert.False(await _cache.ContainsAsync(Key("a[x]b:1")));
        }

        [Fact]
        public async Task RemoveAsync_ManyOnAPrefixedDecorator_RemovesThePrefixedKeys()
        {
            RedisCacheDecorator prefixed = new PrefixedRedisCacheDecorator(_redis.Redis);
            string app = "app:" + _prefix;
            await prefixed.SetAsync(_prefix + "a", 1);
            await _cache.SetAsync(Key("a"), 2);

            await prefixed.RemoveAsync([_prefix + "a"]);

            Assert.False(await _redis.Database.KeyExistsAsync(app + "a"));
            Assert.True(await _cache.ContainsAsync(Key("a")));
        }

        [Fact]
        public async Task RemoveAsync_Many_RemovesEach()
        {
            await _cache.SetAsync(Key("a"), 1);
            await _cache.SetAsync(Key("b"), 2);
            await _cache.SetAsync(Key("c"), 3);

            await _cache.RemoveAsync([Key("a"), Key("c"), Key("missing")]);

            Assert.False(await _cache.ContainsAsync(Key("a")));
            Assert.True(await _cache.ContainsAsync(Key("b")));
            Assert.False(await _cache.ContainsAsync(Key("c")));
        }

        [Fact]
        public async Task PublishAsync_ReachesASubscriber()
        {
            string channel = Key("invalidation");
            TaskCompletionSource<string> received = new(TaskCreationOptions.RunContinuationsAsynchronously);
            _cache.Subscribe(channel, key => received.TrySetResult(key));
            await Task.Delay(200);

            await _cache.PublishAsync(channel, "customer");

            Assert.Equal("customer", await received.Task.WaitAsync(TimeSpan.FromSeconds(5)));
        }

        [Fact]
        public async Task PublishAsync_ChannelIsLiteral_AStarDoesNotMatchOtherChannels()
        {
            TaskCompletionSource<string> received = new(TaskCreationOptions.RunContinuationsAsynchronously);
            _cache.Subscribe(Key("invalidation*"), key => received.TrySetResult(key));
            await Task.Delay(200);

            await _cache.PublishAsync(Key("invalidation-other"), "customer");

            await Assert.ThrowsAsync<TimeoutException>(() => received.Task.WaitAsync(TimeSpan.FromMilliseconds(500)));
        }

        [Fact]
        public async Task TwoDecorators_SeeEachOthersWrites()
        {
            RedisCacheDecorator other = new(_redis.Redis);

            await _cache.SetAsync(Key("customer"), new Customer { Name = "Customer 1" });

            Assert.Equal("Customer 1", (await other.GetAsync<Customer>(Key("customer")))!.Name);
        }

        [Fact]
        public async Task SetAsync_ManyInParallel_AllStored()
        {
            await Task.WhenAll(Enumerable.Range(0, 200).Select(i => _cache.SetAsync(Key($"n:{i}"), i, TimeSpan.FromMinutes(1))));

            for (int i = 0; i < 200; i++)
                Assert.Equal(i, await _cache.GetAsync<int>(Key($"n:{i}")));
        }
    }
}
