using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace MammothCache
{
    /// <summary>
    /// A memory cache in front of Redis: reads are served from memory when they can, and every write or removal tells the other servers to drop or reload their copy.
    /// A copy in memory expires when the Redis entry does. Create one per process, since each instance subscribes to <see cref="Channel"/>.
    /// </summary>
    public class LayeredCacheDecorator : ICache
    {
        /// <summary>
        /// The Redis channel that carries the keys whose memory copies are out of date.
        /// </summary>
        public const string Channel = "mammothcache:invalidation";

        private readonly InMemoryCacheDecorator _memory;
        private readonly RedisCacheDecorator _redis;

        /// <summary>
        /// Initializes a new instance of the <see cref="LayeredCacheDecorator"/> class and subscribes to <see cref="Channel"/>.
        /// </summary>
        /// <param name="memory">The cache in front</param>
        /// <param name="redis">The cache shared by every server</param>
        public LayeredCacheDecorator(InMemoryCacheDecorator memory, RedisCacheDecorator redis)
        {
            _memory = memory ?? throw new ArgumentNullException(nameof(memory));
            _redis = redis ?? throw new ArgumentNullException(nameof(redis));
            _redis.Subscribe(Channel, key => _ = ReloadAsync(key));
        }

        public T Get<T>(string key)
            => _memory.Contains(key) ? _memory.Get<T>(key) : _redis.Get<T>(key);

        public async Task<T> GetAsync<T>(string key)
        {
            if (_memory.Contains(key))
                return _memory.Get<T>(key);

            RawCacheEntry entry = await _redis.GetRawWithExpiryAsync(key);
            if (string.IsNullOrEmpty(entry.Value))
                return default;

            KeepInMemory(key, entry);
            return _memory.Get<T>(key);
        }

        public bool Contains(string key)
            => _memory.Contains(key) || _redis.Contains(key);

        public async Task<bool> ContainsAsync(string key)
            => _memory.Contains(key) || await _redis.ContainsAsync(key);

        public void Set<T>(string key, T value, TimeSpan? expiry = null)
            => SetAsync(key, value, expiry).GetAwaiter().GetResult();

        public async Task SetAsync<T>(string key, T value, TimeSpan? expiry = null)
        {
            if (expiry is TimeSpan lifetime)
            {
                await SetAsync(key, value, DateTimeOffset.UtcNow + lifetime);
                return;
            }

            _memory.Set(key, value);
            await _redis.SetAsync(key, value);
            await _redis.PublishAsync(Channel, key);
        }

        public void Set<T>(string key, T value, DateTimeOffset expiresAt)
            => SetAsync(key, value, expiresAt).GetAwaiter().GetResult();

        public async Task SetAsync<T>(string key, T value, DateTimeOffset expiresAt)
        {
            _memory.Set(key, value, expiresAt);
            await _redis.SetAsync(key, value, expiresAt);
            await _redis.PublishAsync(Channel, key);
        }

        public void Remove(string key, bool exactMatch = true)
            => RemoveAsync(key, exactMatch).GetAwaiter().GetResult();

        public async Task RemoveAsync(string key, bool exactMatch = true)
        {
            if (!exactMatch)
                throw new NotSupportedException("Removing by prefix is not supported in front of a memory cache, which cannot list its keys.");

            _memory.Remove(key);
            await _redis.RemoveAsync(key);
            await _redis.PublishAsync(Channel, key);
        }

        public async Task RemoveAsync(IEnumerable<string> keys)
        {
            string[] all = keys.ToArray();
            await _memory.RemoveAsync(all);
            await _redis.RemoveAsync(all);
            foreach (string key in all)
                await _redis.PublishAsync(Channel, key);
        }

        /// <summary>
        /// Replaces the memory copy with what Redis holds now, or drops it; when Redis cannot be read, the copy is dropped so the next read goes to Redis.
        /// </summary>
        private async Task ReloadAsync(string key)
        {
            try
            {
                RawCacheEntry entry = await _redis.GetRawWithExpiryAsync(key);
                if (string.IsNullOrEmpty(entry.Value))
                    _memory.Remove(key);
                else
                    KeepInMemory(key, entry);
            }
            catch (Exception)
            {
                _memory.Remove(key);
            }
        }

        private void KeepInMemory(string key, RawCacheEntry entry)
        {
            if (entry.ExpiresAt is DateTimeOffset expiresAt)
                _memory.SetRaw(key, entry.Value, expiresAt);
            else
                _memory.SetRaw(key, entry.Value);
        }
    }
}
