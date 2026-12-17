using System;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.Tasks;

namespace MammothCache
{
    public partial class RedisCacheDecorator
    {
        private static readonly JsonSerializerOptions SharedSerializationOptions = SerializationOptions;

        public static JsonSerializerOptions SerializationOptions
        {
            get
            {
                JsonSerializerOptions opts = new()
                {
                    ReferenceHandler = ReferenceHandler.IgnoreCycles,
                    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
                    WriteIndented = false
                };

                return opts;
            }
        }

        public virtual void Set<T>(string key, T value, TimeSpan? expiry)
            => _cache.StringSet(GetKey(key), JsonSerializer.Serialize(value, SharedSerializationOptions), expiry, false);

        public Task SetAsync<T>(string key, T value, TimeSpan? expiry = null)
            => _cache.StringSetAsync(GetKey(key), JsonSerializer.Serialize(value, SharedSerializationOptions), expiry, false);

        public virtual void Set<T>(string key, T value, DateTimeOffset expiresAt)
        {
            TimeSpan expiry = expiresAt - DateTimeOffset.UtcNow;
            if (expiry <= TimeSpan.Zero)
            {
                _cache.KeyDelete(GetKey(key));
                return;
            }

            _cache.StringSet(GetKey(key), JsonSerializer.Serialize(value, SharedSerializationOptions), expiry, false);
        }

        public async Task SetAsync<T>(string key, T value, DateTimeOffset expiresAt)
        {
            TimeSpan expiry = expiresAt - DateTimeOffset.UtcNow;
            if (expiry <= TimeSpan.Zero)
            {
                await _cache.KeyDeleteAsync(GetKey(key));
                return;
            }

            await _cache.StringSetAsync(GetKey(key), JsonSerializer.Serialize(value, SharedSerializationOptions), expiry, false);
        }
    }
}