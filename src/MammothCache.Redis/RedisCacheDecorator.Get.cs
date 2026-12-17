using System;
using System.Text.Json;
using System.Threading.Tasks;
using StackExchange.Redis;

namespace MammothCache
{
    public partial class RedisCacheDecorator : ICache
    {
        protected readonly IDatabase _cache;
        private readonly IConnectionMultiplexer _connectionMultiplexer;

        private readonly string _keyPrefix;

        public RedisCacheDecorator(IConnectionMultiplexer redis)
            : this(redis, new RedisCacheOptions())
        {
        }

        public RedisCacheDecorator(IConnectionMultiplexer redis, RedisCacheOptions options)
        {
            ArgumentNullException.ThrowIfNull(redis);
            ArgumentNullException.ThrowIfNull(options);

            _cache = redis.GetDatabase();
            _connectionMultiplexer = redis;
            _keyPrefix = options.KeyPrefix ?? "";
        }

        protected virtual string GetKey(string key) => _keyPrefix + key;

        public virtual T Get<T>(string key)
        {
            RedisValue value = _cache.StringGet(GetKey(key));
            string jsonString = value.ToString();
            return !value.IsNull ? JsonSerializer.Deserialize<T>(jsonString, (JsonSerializerOptions)null) : default;
        }

        public async Task<T> GetAsync<T>(string key)
        {
            RedisValue value = await _cache.StringGetAsync(GetKey(key));
            string jsonString = value.ToString();
            return !value.IsNull ? JsonSerializer.Deserialize<T>(jsonString, (JsonSerializerOptions)null) : default;
        }

        public async Task<string> GetRawAsync(string key)
        {
            RedisValue value = await _cache.StringGetAsync(GetKey(key));
            return value.ToString();
        }

        /// <summary>
        /// Gets the stored text of an entry with the moment it expires, so a copy elsewhere can expire with it.
        /// </summary>
        /// <param name="key">The identifier of the cache entry</param>
        /// <returns>The entry, with a null value when there is none and a null expiry when it never expires</returns>
        public async Task<RawCacheEntry> GetRawWithExpiryAsync(string key)
        {
            RedisValueWithExpiry entry = await _cache.StringGetWithExpiryAsync(GetKey(key));
            string value = entry.Value.IsNull ? null : entry.Value.ToString();
            DateTimeOffset? expiresAt = entry.Expiry is TimeSpan expiry ? DateTimeOffset.UtcNow + expiry : null;
            return new RawCacheEntry(value, expiresAt);
        }
    }
}