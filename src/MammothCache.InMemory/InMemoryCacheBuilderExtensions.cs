using System;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace MammothCache
{
    /// <summary>
    /// Adds the in-memory cache to <see cref="MammothCacheBuilder"/>.
    /// </summary>
    public static class InMemoryCacheBuilderExtensions
    {
        /// <summary>
        /// Makes <see cref="ICache"/> an <see cref="InMemoryCacheDecorator"/> on the application's <see cref="IMemoryCache"/>, which is added when missing.
        /// </summary>
        /// <param name="builder">The builder</param>
        /// <returns>The builder</returns>
        public static MammothCacheBuilder WithInMemory(this MammothCacheBuilder builder)
        {
            ArgumentNullException.ThrowIfNull(builder);

            builder.Services.AddMemoryCache();

            builder.Services.TryAddSingleton(sp => new InMemoryCacheDecorator(sp.GetRequiredService<IMemoryCache>()));
            return builder.WithCache(sp => sp.GetRequiredService<InMemoryCacheDecorator>());
        }
    }
}
