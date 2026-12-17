using System;
using System.Linq;
using Microsoft.Extensions.DependencyInjection;

namespace MammothCache
{
    /// <summary>
    /// Chooses the cache that <see cref="ICache"/> resolves to; providers add their own methods, such as WithInMemory and WithRedis.
    /// </summary>
    public class MammothCacheBuilder
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="MammothCacheBuilder"/> class.
        /// </summary>
        /// <param name="services">The service collection the cache is registered in</param>
        public MammothCacheBuilder(IServiceCollection services)
        {
            Services = services ?? throw new ArgumentNullException(nameof(services));
        }

        /// <summary>
        /// The service collection the cache is registered in.
        /// </summary>
        public IServiceCollection Services { get; }

        /// <summary>
        /// Makes <see cref="ICache"/> resolve to <typeparamref name="TCache"/>, one instance per application; a later call replaces it.
        /// </summary>
        /// <typeparam name="TCache">The cache implementation</typeparam>
        /// <param name="implementationFactory">Creates the cache; without one, the container constructs <typeparamref name="TCache"/></param>
        /// <returns>This builder</returns>
        public MammothCacheBuilder WithCache<TCache>(Func<IServiceProvider, TCache> implementationFactory = null)
            where TCache : class, ICache
        {
            foreach (ServiceDescriptor existing in Services.Where(x => x.ServiceType == typeof(ICache)).ToList())
                Services.Remove(existing);

            if (implementationFactory is null)
                Services.AddSingleton<ICache, TCache>();
            else
                Services.AddSingleton<ICache>(implementationFactory);

            return this;
        }
    }
}
