using Microsoft.Extensions.DependencyInjection;

namespace MammothCache.Extensions.DependencyInjection.Tests
{
    public class MammothCacheBuilderTests
    {
        [Fact]
        public void AddMammothCache_ReturnsTheSameServiceCollection()
        {
            ServiceCollection services = new();

            IServiceCollection result = services.AddMammothCache(cache => cache.WithCache<FakeCache>());

            Assert.Same(services, result);
        }

        [Fact]
        public void AddMammothCache_GivesTheBuilderTheServiceCollection()
        {
            ServiceCollection services = new();
            IServiceCollection? seen = null;

            services.AddMammothCache(cache => seen = cache.Services);

            Assert.Same(services, seen);
        }

        [Fact]
        public void AddMammothCache_NullServices_Throws()
        {
            Assert.Throws<ArgumentNullException>(() => ServiceCollectionExtensions.AddMammothCache(null!, _ => { }));
        }

        [Fact]
        public void AddMammothCache_NullConfigure_Throws()
        {
            Assert.Throws<ArgumentNullException>(() => new ServiceCollection().AddMammothCache(null!));
        }

        [Fact]
        public void Constructor_NullServices_Throws()
        {
            Assert.Throws<ArgumentNullException>(() => new MammothCacheBuilder(null!));
        }

        [Fact]
        public void AddMammothCache_NothingChosen_RegistersNoCache()
        {
            ServiceCollection services = new();

            services.AddMammothCache(_ => { });

            Assert.Null(services.BuildServiceProvider().GetService<ICache>());
        }

        [Fact]
        public void WithCache_Type_ResolvesThatType()
        {
            ServiceProvider provider = new ServiceCollection().AddMammothCache(cache => cache.WithCache<FakeCache>()).BuildServiceProvider();

            Assert.IsType<FakeCache>(provider.GetRequiredService<ICache>());
        }

        [Fact]
        public void WithCache_IsOneInstancePerApplication()
        {
            ServiceProvider provider = new ServiceCollection().AddMammothCache(cache => cache.WithCache<FakeCache>()).BuildServiceProvider();

            using IServiceScope first = provider.CreateScope();
            using IServiceScope second = provider.CreateScope();

            Assert.Same(first.ServiceProvider.GetRequiredService<ICache>(), second.ServiceProvider.GetRequiredService<ICache>());
            Assert.Same(provider.GetRequiredService<ICache>(), first.ServiceProvider.GetRequiredService<ICache>());
        }

        [Fact]
        public void WithCache_Factory_IsUsed()
        {
            FakeCache cache = new();
            ServiceProvider provider = new ServiceCollection().AddMammothCache(x => x.WithCache(_ => cache)).BuildServiceProvider();

            Assert.Same(cache, provider.GetRequiredService<ICache>());
        }

        [Fact]
        public void WithCache_Factory_CanResolveOtherServices()
        {
            ServiceCollection services = new();
            services.AddSingleton<Dependency>();
            services.AddMammothCache(x => x.WithCache(sp => new CacheWithDependency(sp.GetRequiredService<Dependency>())));
            ServiceProvider provider = services.BuildServiceProvider();

            CacheWithDependency cache = Assert.IsType<CacheWithDependency>(provider.GetRequiredService<ICache>());

            Assert.Same(provider.GetRequiredService<Dependency>(), cache.Dependency);
        }

        [Fact]
        public void WithCache_Type_GetsItsDependenciesInjected()
        {
            ServiceCollection services = new();
            services.AddSingleton<Dependency>();
            services.AddMammothCache(x => x.WithCache<CacheWithDependency>());

            Assert.NotNull(Assert.IsType<CacheWithDependency>(services.BuildServiceProvider().GetRequiredService<ICache>()).Dependency);
        }

        [Fact]
        public void WithCache_Twice_TheLastOneWinsAndOnlyOneIsRegistered()
        {
            ServiceCollection services = new();

            services.AddMammothCache(cache => cache.WithCache<FakeCache>().WithCache<OtherFakeCache>());

            Assert.Single(services, x => x.ServiceType == typeof(ICache));
            Assert.IsType<OtherFakeCache>(services.BuildServiceProvider().GetRequiredService<ICache>());
        }

        [Fact]
        public void WithCache_ReplacesAnICacheTheApplicationRegistered()
        {
            ServiceCollection services = new();
            services.AddScoped<ICache, FakeCache>();

            services.AddMammothCache(cache => cache.WithCache<OtherFakeCache>());

            ServiceDescriptor registration = Assert.Single(services, x => x.ServiceType == typeof(ICache));
            Assert.Equal(ServiceLifetime.Singleton, registration.Lifetime);
        }

        [Fact]
        public void AddMammothCache_Twice_TheLastOneWins()
        {
            ServiceCollection services = new();

            services.AddMammothCache(cache => cache.WithCache<FakeCache>());
            services.AddMammothCache(cache => cache.WithCache<OtherFakeCache>());

            Assert.IsType<OtherFakeCache>(services.BuildServiceProvider().GetRequiredService<ICache>());
        }

        [Fact]
        public void WithCache_ReturnsTheBuilderForChaining()
        {
            MammothCacheBuilder builder = new(new ServiceCollection());

            Assert.Same(builder, builder.WithCache<FakeCache>());
        }

        [Fact]
        public void WithCache_LeavesOtherRegistrationsAlone()
        {
            ServiceCollection services = new();
            services.AddSingleton<Dependency>();

            services.AddMammothCache(cache => cache.WithCache<FakeCache>());

            Assert.Single(services, x => x.ServiceType == typeof(Dependency));
        }
    }
}
