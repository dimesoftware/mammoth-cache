using System;
using System.Linq;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using StackExchange.Redis;

namespace MammothCache
{
    /// <summary>
    /// Adds Redis, and a memory cache in front of it, to <see cref="MammothCacheBuilder"/>.
    /// </summary>
    public static class RedisCacheBuilderExtensions
    {
        /// <summary>
        /// Makes <see cref="ICache"/> a <see cref="RedisCacheDecorator"/> on a connection to <paramref name="connectionString"/>, opened on first use.
        /// When the application already registers an <see cref="IConnectionMultiplexer"/>, that connection is used instead.
        /// </summary>
        /// <param name="builder">The builder</param>
        /// <param name="connectionString">The StackExchange.Redis connection string, such as "localhost:6379"</param>
        /// <param name="configure">Configures how keys are stored, such as their prefix</param>
        /// <returns>The builder</returns>
        public static MammothCacheBuilder WithRedis(this MammothCacheBuilder builder, string connectionString, Action<RedisCacheOptions> configure = null)
        {
            ArgumentNullException.ThrowIfNull(builder);
            ArgumentException.ThrowIfNullOrWhiteSpace(connectionString);

            builder.Services.TryAddSingleton<IConnectionMultiplexer>(_ => ConnectionMultiplexer.Connect(connectionString));
            return builder.WithRedis(configure);
        }

        /// <summary>
        /// Makes <see cref="ICache"/> a <see cref="RedisCacheDecorator"/> on the <see cref="IConnectionMultiplexer"/> the application registers.
        /// </summary>
        /// <param name="builder">The builder</param>
        /// <param name="configure">Configures how keys are stored, such as their prefix</param>
        /// <returns>The builder</returns>
        public static MammothCacheBuilder WithRedis(this MammothCacheBuilder builder, Action<RedisCacheOptions> configure = null)
        {
            ArgumentNullException.ThrowIfNull(builder);

            RedisCacheOptions options = new();
            configure?.Invoke(options);

            builder.Services.RemoveAll<RedisCacheDecorator>();
            builder.Services.AddSingleton(sp => new RedisCacheDecorator(sp.GetRequiredService<IConnectionMultiplexer>(), options));
            return builder.WithCache(sp => sp.GetRequiredService<RedisCacheDecorator>());
        }

        /// <summary>
        /// Puts a memory cache in front of the Redis cache chosen with WithRedis, kept in step across servers through Redis pub/sub; see <see cref="LayeredCacheDecorator"/>.
        /// </summary>
        /// <param name="builder">The builder</param>
        /// <returns>The builder</returns>
        /// <exception cref="InvalidOperationException">WithRedis was not called first</exception>
        public static MammothCacheBuilder WithMemoryLayer(this MammothCacheBuilder builder)
        {
            ArgumentNullException.ThrowIfNull(builder);

            if (!builder.Services.Any(x => x.ServiceType == typeof(RedisCacheDecorator)))
                throw new InvalidOperationException("Call WithRedis before WithMemoryLayer: the memory layer sits in front of Redis.");

            builder.Services.AddMemoryCache();

            builder.Services.TryAddSingleton(sp => new InMemoryCacheDecorator(sp.GetRequiredService<IMemoryCache>()));
            builder.Services.TryAddSingleton(sp => new LayeredCacheDecorator(sp.GetRequiredService<InMemoryCacheDecorator>(), sp.GetRequiredService<RedisCacheDecorator>()));
            return builder.WithCache(sp => sp.GetRequiredService<LayeredCacheDecorator>());
        }
    }
}
