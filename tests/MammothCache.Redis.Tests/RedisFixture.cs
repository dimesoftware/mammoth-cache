using StackExchange.Redis;

namespace MammothCache.Redis.Tests
{
    public sealed class RedisFixture : IDisposable
    {
        public RedisFixture()
        {
            string connection = Environment.GetEnvironmentVariable("MAMMOTHCACHE_REDIS") ?? "localhost:6379,allowAdmin=true";
            Redis = ConnectionMultiplexer.Connect(connection);
        }

        public ConnectionMultiplexer Redis { get; }

        public IDatabase Database => Redis.GetDatabase();

        public void Dispose() => Redis.Dispose();
    }
}
