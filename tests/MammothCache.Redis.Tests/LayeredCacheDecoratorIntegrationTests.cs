using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.DependencyInjection;
using StackExchange.Redis;

namespace MammothCache.Redis.Tests
{
    [Trait("Category", "Integration")]
    public sealed class LayeredCacheDecoratorIntegrationTests : IClassFixture<RedisFixture>, IAsyncLifetime
    {
        private static readonly TimeSpan MessageDelay = TimeSpan.FromMilliseconds(300);

        private readonly RedisFixture _redis;
        private readonly string _prefix = $"mammothcache-tests:{Guid.NewGuid():N}:";

        public LayeredCacheDecoratorIntegrationTests(RedisFixture redis)
        {
            _redis = redis;
        }

        private string Key(string name) => _prefix + name;

        private (LayeredCacheDecorator Cache, InMemoryCacheDecorator Memory) Server()
        {
            InMemoryCacheDecorator memory = new(new MemoryCache(new MemoryCacheOptions()));
            return (new LayeredCacheDecorator(memory, new RedisCacheDecorator(_redis.Redis)), memory);
        }

        public Task InitializeAsync() => Task.CompletedTask;

        private static async Task Eventually(Func<bool> condition)
        {
            DateTime until = DateTime.UtcNow.AddSeconds(5);
            while (!condition() && DateTime.UtcNow < until)
                await Task.Delay(25);

            Assert.True(condition(), "the other server did not catch up within 5 seconds");
        }

        public async Task DisposeAsync()
        {
            foreach (System.Net.EndPoint endpoint in _redis.Redis.GetEndPoints())
                foreach (RedisKey key in _redis.Redis.GetServer(endpoint).Keys(pattern: "*" + _prefix + "*"))
                    await _redis.Database.KeyDeleteAsync(key);
        }

        [Fact]
        public async Task SetAsync_OnOneServer_ReplacesTheOtherServersCopy()
        {
            (LayeredCacheDecorator a, _) = Server();
            (LayeredCacheDecorator b, InMemoryCacheDecorator bMemory) = Server();
            await Task.Delay(MessageDelay);
            await b.SetAsync(Key("customer"), "old", DateTimeOffset.UtcNow.AddMinutes(1));

            await a.SetAsync(Key("customer"), "new", DateTimeOffset.UtcNow.AddMinutes(1));
            await Eventually(() => bMemory.Get<string>(Key("customer")) == "new");

            Assert.Equal("new", await b.GetAsync<string>(Key("customer")));
        }

        [Fact]
        public async Task RemoveAsync_OnOneServer_DropsTheOtherServersCopy()
        {
            (LayeredCacheDecorator a, _) = Server();
            (LayeredCacheDecorator b, InMemoryCacheDecorator bMemory) = Server();
            await Task.Delay(MessageDelay);
            await b.SetAsync(Key("customer"), "value", DateTimeOffset.UtcNow.AddMinutes(1));

            await a.RemoveAsync(Key("customer"));
            await Eventually(() => !bMemory.Contains(Key("customer")));

            Assert.Null(await b.GetAsync<string>(Key("customer")));
        }

        [Fact]
        public async Task RemoveAsyncMany_OnOneServer_DropsTheOtherServersCopies()
        {
            (LayeredCacheDecorator a, _) = Server();
            (LayeredCacheDecorator b, InMemoryCacheDecorator bMemory) = Server();
            await Task.Delay(MessageDelay);
            await b.SetAsync(Key("x"), 1);
            await b.SetAsync(Key("y"), 2);

            await a.RemoveAsync([Key("x"), Key("y")]);

            await Eventually(() => !bMemory.Contains(Key("x")) && !bMemory.Contains(Key("y")));
        }

        [Fact]
        public async Task GetAsync_WrittenByAnotherServer_ComesFromRedisThenFromMemory()
        {
            (LayeredCacheDecorator a, _) = Server();
            (LayeredCacheDecorator b, InMemoryCacheDecorator bMemory) = Server();
            await a.SetAsync(Key("customer"), new Customer { Name = "Customer 1" }, DateTimeOffset.UtcNow.AddMinutes(1));
            bMemory.Remove(Key("customer"));

            Customer? first = await b.GetAsync<Customer>(Key("customer"));
            await _redis.Database.KeyDeleteAsync(Key("customer"));
            Customer? second = await b.GetAsync<Customer>(Key("customer"));

            Assert.Equal("Customer 1", first!.Name);
            Assert.Equal("Customer 1", second!.Name);
        }

        [Fact]
        public async Task MemoryCopy_ExpiresWithRedis()
        {
            (LayeredCacheDecorator a, InMemoryCacheDecorator aMemory) = Server();

            await a.SetAsync(Key("customer"), 1, DateTimeOffset.UtcNow.AddMilliseconds(1500));
            await Task.Delay(2000);

            Assert.False(aMemory.Contains(Key("customer")));
            Assert.False(await _redis.Database.KeyExistsAsync(Key("customer")));
            Assert.Equal(0, await a.GetAsync<int>(Key("customer")));
        }

        [Fact]
        public async Task SetAsync_Expiry_StoresATimeToLiveInRedis()
        {
            (LayeredCacheDecorator a, _) = Server();

            await a.SetAsync(Key("customer"), 1, TimeSpan.FromMinutes(5));

            TimeSpan? ttl = await _redis.Database.KeyTimeToLiveAsync(Key("customer"));
            Assert.InRange(ttl!.Value, TimeSpan.FromMinutes(4), TimeSpan.FromMinutes(5));
        }

        [Fact]
        public async Task AddMammothCache_WithRedisAndMemoryLayer_WorksEndToEnd()
        {
            string connection = Environment.GetEnvironmentVariable("MAMMOTHCACHE_REDIS") ?? "localhost:6379";
            await using ServiceProvider first = new ServiceCollection().AddMammothCache(cache => cache.WithRedis(connection, redis => redis.KeyPrefix = _prefix).WithMemoryLayer()).BuildServiceProvider();
            await using ServiceProvider second = new ServiceCollection().AddMammothCache(cache => cache.WithRedis(connection, redis => redis.KeyPrefix = _prefix).WithMemoryLayer()).BuildServiceProvider();
            ICache a = first.GetRequiredService<ICache>();
            ICache b = second.GetRequiredService<ICache>();
            await Task.Delay(MessageDelay);

            await b.SetAsync("customer", "old", DateTimeOffset.UtcNow.AddMinutes(1));
            await a.SetAsync("customer", "new", DateTimeOffset.UtcNow.AddMinutes(1));
            InMemoryCacheDecorator bMemory = second.GetRequiredService<InMemoryCacheDecorator>();
            await Eventually(() => bMemory.Get<string>("customer") == "new");

            Assert.Equal("new", await b.GetAsync<string>("customer"));
            Assert.Equal("\"new\"", (string?)await _redis.Database.StringGetAsync(_prefix + "customer"));
        }

        [Fact]
        public async Task AddMammothCache_WithRedis_UsesTheConnectionString()
        {
            string connection = Environment.GetEnvironmentVariable("MAMMOTHCACHE_REDIS") ?? "localhost:6379";
            await using ServiceProvider provider = new ServiceCollection().AddMammothCache(cache => cache.WithRedis(connection)).BuildServiceProvider();
            ICache cache = provider.GetRequiredService<ICache>();

            await cache.SetAsync(Key("customer"), 42);

            Assert.Equal(42, await cache.GetAsync<int>(Key("customer")));
            Assert.Equal("42", (string?)await _redis.Database.StringGetAsync(Key("customer")));
        }
    }
}
