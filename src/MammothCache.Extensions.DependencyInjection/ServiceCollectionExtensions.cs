using System;
using Microsoft.Extensions.DependencyInjection;

namespace MammothCache
{
    /// <summary>
    /// Adds MammothCache to the service collection.
    /// </summary>
    public static class ServiceCollectionExtensions
    {
        /// <summary>
        /// Registers the cache that <see cref="ICache"/> resolves to.
        /// </summary>
        /// <example>
        /// <code>
        /// services.AddMammothCache(cache => cache.WithRedis(connectionString).WithMemoryLayer());
        /// </code>
        /// </example>
        /// <param name="services">The service collection</param>
        /// <param name="configure">Chooses the cache</param>
        /// <returns>The service collection</returns>
        public static IServiceCollection AddMammothCache(this IServiceCollection services, Action<MammothCacheBuilder> configure)
        {
            ArgumentNullException.ThrowIfNull(services);
            ArgumentNullException.ThrowIfNull(configure);

            configure(new MammothCacheBuilder(services));
            return services;
        }
    }
}
