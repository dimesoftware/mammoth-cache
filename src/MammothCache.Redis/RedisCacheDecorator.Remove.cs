using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Text;
using System.Threading.Tasks;
using StackExchange.Redis;

namespace MammothCache
{
    public partial class RedisCacheDecorator
    {
        public virtual void Remove(string key, bool exactMatch = true)
        {
            if (exactMatch)
            {
                _cache.KeyDelete(GetKey(key));
                return;
            }

            foreach (RedisKey redisKey in KeysStartingWith(key))
                _cache.KeyDelete(redisKey);
        }

        public async Task RemoveAsync(string key, bool exactMatch = true)
        {
            if (exactMatch)
            {
                await _cache.KeyDeleteAsync(GetKey(key));
                return;
            }

            foreach (RedisKey redisKey in KeysStartingWith(key))
                await _cache.KeyDeleteAsync(redisKey);
        }

        public async Task RemoveAsync(IEnumerable<string> keys)
        {
            RedisKey[] keysToRemove = keys.Select(x => new RedisKey(GetKey(x))).ToArray();
            if (keysToRemove.Length == 0)
                return;

            await _cache.KeyDeleteAsync(keysToRemove);
        }

        private IEnumerable<RedisKey> KeysStartingWith(string key)
        {
            string pattern = EscapeGlob(GetKey(key)) + "*";
            foreach (EndPoint endpoint in _connectionMultiplexer.GetEndPoints())
            {
                IServer server = _connectionMultiplexer.GetServer(endpoint);
                foreach (RedisKey redisKey in server.Keys(_cache.Database, pattern: pattern))
                    yield return redisKey;
            }
        }

        /// <summary>
        /// Escapes the characters Redis reads as a glob, so a key matches itself only.
        /// </summary>
        private static string EscapeGlob(string key)
        {
            StringBuilder escaped = new(key.Length);
            foreach (char c in key)
            {
                if (c is '*' or '?' or '[' or ']' or '\\')
                    escaped.Append('\\');

                escaped.Append(c);
            }

            return escaped.ToString();
        }
    }
}
