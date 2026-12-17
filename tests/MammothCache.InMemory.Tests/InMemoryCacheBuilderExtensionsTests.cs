using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace MammothCache.InMemory.Tests
{
    public class InMemoryCacheBuilderExtensionsTests
    {
        [Fact]
        public void WithInMemory_ResolvesAnInMemoryCache()
        {
            ServiceProvider provider = new ServiceCollection().AddMammothCache(cache => cache.WithInMemory()).BuildServiceProvider();

            Assert.IsType<InMemoryCacheDecorator>(provider.GetRequiredService<ICache>());
        }

        [Fact]
        public void WithInMemory_UsesTheApplicationsMemoryCache()
        {
            ServiceProvider provider = new ServiceCollection().AddMammothCache(cache => cache.WithInMemory()).BuildServiceProvider();

            InMemoryCacheDecorator cache = Assert.IsType<InMemoryCacheDecorator>(provider.GetRequiredService<ICache>());

            Assert.Same(provider.GetRequiredService<IMemoryCache>(), cache.Cache);
        }

        [Fact]
        public void WithInMemory_AlsoResolvesTheDecoratorItself()
        {
            ServiceProvider provider = new ServiceCollection().AddMammothCache(cache => cache.WithInMemory()).BuildServiceProvider();

            Assert.Same(provider.GetRequiredService<InMemoryCacheDecorator>(), provider.GetRequiredService<ICache>());
        }

        [Fact]
        public void WithInMemory_IsOneInstancePerApplication()
        {
            ServiceProvider provider = new ServiceCollection().AddMammothCache(cache => cache.WithInMemory()).BuildServiceProvider();
            using IServiceScope scope = provider.CreateScope();

            Assert.Same(provider.GetRequiredService<ICache>(), scope.ServiceProvider.GetRequiredService<ICache>());
        }

        [Fact]
        public async Task WithInMemory_CacheWorks()
        {
            ServiceProvider provider = new ServiceCollection().AddMammothCache(cache => cache.WithInMemory()).BuildServiceProvider();
            ICache cache = provider.GetRequiredService<ICache>();

            await cache.SetAsync("customer", new Customer { Name = "Customer 1" }, DateTimeOffset.UtcNow.AddMinutes(1));

            Assert.Equal("Customer 1", (await cache.GetAsync<Customer>("customer"))!.Name);
        }

        [Fact]
        public void WithInMemory_KeepsTheApplicationsOwnMemoryCacheRegistration()
        {
            ServiceCollection services = new();
            services.AddMemoryCache(options => options.CompactionPercentage = 0.5);

            services.AddMammothCache(cache => cache.WithInMemory());

            Assert.Single(services, x => x.ServiceType == typeof(IMemoryCache));
            Assert.Equal(0.5, services.BuildServiceProvider().GetRequiredService<IOptions<MemoryCacheOptions>>().Value.CompactionPercentage);
        }

        [Fact]
        public void WithInMemory_Twice_RegistersOneDecorator()
        {
            ServiceCollection services = new();

            services.AddMammothCache(cache => cache.WithInMemory().WithInMemory());

            Assert.Single(services, x => x.ServiceType == typeof(InMemoryCacheDecorator));
            Assert.Single(services, x => x.ServiceType == typeof(ICache));
        }

        [Fact]
        public void WithInMemory_NullBuilder_Throws()
        {
            Assert.Throws<ArgumentNullException>(() => InMemoryCacheBuilderExtensions.WithInMemory(null!));
        }

        [Fact]
        public void WithInMemory_ReturnsTheBuilder()
        {
            MammothCacheBuilder builder = new(new ServiceCollection());

            Assert.Same(builder, builder.WithInMemory());
        }
    }
}
