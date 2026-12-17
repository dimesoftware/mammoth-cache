using StackExchange.Redis;

namespace MammothCache.Redis.Tests
{
    public class PrefixedRedisCacheDecorator(IConnectionMultiplexer redis) : RedisCacheDecorator(redis)
    {
        protected override string GetKey(string key) => $"app:{key}";
    }
}
