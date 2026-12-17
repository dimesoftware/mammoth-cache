using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Moq;
using StackExchange.Redis;

namespace MammothCache.Redis.Tests
{
    public class RedisCacheBuilderExtensionsTests
    {
        private readonly RedisHarness _redis = new();

        private ServiceCollection ServicesWithRedis()
        {
            ServiceCollection services = new();
            services.AddSingleton(_redis.Redis.Object);
            return services;
        }

        [Fact]
        public void WithRedis_ResolvesARedisCache()
        {
            ServiceProvider provider = ServicesWithRedis().AddMammothCache(cache => cache.WithRedis()).BuildServiceProvider();

            Assert.IsType<RedisCacheDecorator>(provider.GetRequiredService<ICache>());
        }

        [Fact]
        public void WithRedis_AlsoResolvesTheDecoratorItself()
        {
            ServiceProvider provider = ServicesWithRedis().AddMammothCache(cache => cache.WithRedis()).BuildServiceProvider();

            Assert.Same(provider.GetRequiredService<RedisCacheDecorator>(), provider.GetRequiredService<ICache>());
        }

        [Fact]
        public void WithRedis_IsOneInstancePerApplication()
        {
            ServiceProvider provider = ServicesWithRedis().AddMammothCache(cache => cache.WithRedis()).BuildServiceProvider();
            using IServiceScope scope = provider.CreateScope();

            Assert.Same(provider.GetRequiredService<ICache>(), scope.ServiceProvider.GetRequiredService<ICache>());
        }

        [Fact]
        public void WithRedis_UsesTheApplicationsConnection()
        {
            ServiceProvider provider = ServicesWithRedis().AddMammothCache(cache => cache.WithRedis()).BuildServiceProvider();

            provider.GetRequiredService<ICache>();

            _redis.Redis.Verify(x => x.GetDatabase(It.IsAny<int>(), It.IsAny<object>()), Times.Once);
        }

        [Fact]
        public void WithRedis_ConnectionString_KeepsTheApplicationsConnection()
        {
            ServiceCollection services = ServicesWithRedis();

            services.AddMammothCache(cache => cache.WithRedis("unused:6379"));

            ServiceDescriptor connection = Assert.Single(services, x => x.ServiceType == typeof(IConnectionMultiplexer));
            Assert.Same(_redis.Redis.Object, connection.ImplementationInstance);
        }

        [Fact]
        public void WithRedis_ConnectionString_RegistersAConnectionThatOpensOnFirstUse()
        {
            ServiceCollection services = new();

            services.AddMammothCache(cache => cache.WithRedis("localhost:6379"));

            ServiceDescriptor connection = Assert.Single(services, x => x.ServiceType == typeof(IConnectionMultiplexer));
            Assert.Equal(ServiceLifetime.Singleton, connection.Lifetime);
            Assert.NotNull(connection.ImplementationFactory);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   ")]
        public void WithRedis_NoConnectionString_Throws(string? connectionString)
        {
            MammothCacheBuilder builder = new(new ServiceCollection());

            Assert.ThrowsAny<ArgumentException>(() => builder.WithRedis(connectionString!));
        }

        [Fact]
        public void WithRedis_WithoutAnyConnection_ThrowsWhenResolved()
        {
            ServiceProvider provider = new ServiceCollection().AddMammothCache(cache => cache.WithRedis()).BuildServiceProvider();

            Assert.Throws<InvalidOperationException>(() => provider.GetRequiredService<ICache>());
        }

        [Fact]
        public void WithRedis_KeyPrefix_IsPutInFrontOfEveryKey()
        {
            ServiceProvider provider = ServicesWithRedis().AddMammothCache(cache => cache.WithRedis(redis => redis.KeyPrefix = "my-app:")).BuildServiceProvider();

            provider.GetRequiredService<ICache>().Contains("customer");

            _redis.Database.Verify(x => x.KeyExists("my-app:customer", CommandFlags.None), Times.Once);
        }

        [Fact]
        public void WithRedis_NoKeyPrefix_KeepsKeysAsTheyAre()
        {
            ServiceProvider provider = ServicesWithRedis().AddMammothCache(cache => cache.WithRedis()).BuildServiceProvider();

            provider.GetRequiredService<ICache>().Contains("customer");

            _redis.Database.Verify(x => x.KeyExists("customer", CommandFlags.None), Times.Once);
        }

        [Fact]
        public void WithRedis_Twice_TheLastOptionsWin()
        {
            ServiceCollection services = ServicesWithRedis();

            services.AddMammothCache(cache => cache.WithRedis(redis => redis.KeyPrefix = "first:").WithRedis(redis => redis.KeyPrefix = "second:"));
            services.BuildServiceProvider().GetRequiredService<ICache>().Contains("customer");

            Assert.Single(services, x => x.ServiceType == typeof(RedisCacheDecorator));
            _redis.Database.Verify(x => x.KeyExists("second:customer", CommandFlags.None), Times.Once);
        }

        [Fact]
        public void WithRedis_NullBuilder_Throws()
        {
            Assert.Throws<ArgumentNullException>(() => RedisCacheBuilderExtensions.WithRedis(null!));
            Assert.Throws<ArgumentNullException>(() => RedisCacheBuilderExtensions.WithRedis(null!, "localhost"));
        }

        [Fact]
        public void WithMemoryLayer_ResolvesALayeredCache()
        {
            ServiceProvider provider = ServicesWithRedis().AddMammothCache(cache => cache.WithRedis().WithMemoryLayer()).BuildServiceProvider();

            Assert.IsType<LayeredCacheDecorator>(provider.GetRequiredService<ICache>());
        }

        [Fact]
        public void WithMemoryLayer_SubscribesOnceHoweverOftenResolved()
        {
            ServiceProvider provider = ServicesWithRedis().AddMammothCache(cache => cache.WithRedis().WithMemoryLayer()).BuildServiceProvider();

            for (int i = 0; i < 5; i++)
            {
                using IServiceScope scope = provider.CreateScope();
                scope.ServiceProvider.GetRequiredService<ICache>();
            }

            _redis.Subscriber.Verify(x => x.Subscribe(It.IsAny<RedisChannel>(), It.IsAny<Action<RedisChannel, RedisValue>>(), It.IsAny<CommandFlags>()), Times.Once);
        }

        [Fact]
        public void WithMemoryLayer_SubscribesOnlyWhenTheCacheIsFirstResolved()
        {
            ServiceProvider provider = ServicesWithRedis().AddMammothCache(cache => cache.WithRedis().WithMemoryLayer()).BuildServiceProvider();

            _redis.Subscriber.Verify(x => x.Subscribe(It.IsAny<RedisChannel>(), It.IsAny<Action<RedisChannel, RedisValue>>(), It.IsAny<CommandFlags>()), Times.Never);
            provider.GetRequiredService<ICache>();
            _redis.Subscriber.Verify(x => x.Subscribe(It.IsAny<RedisChannel>(), It.IsAny<Action<RedisChannel, RedisValue>>(), It.IsAny<CommandFlags>()), Times.Once);
        }

        [Fact]
        public void WithMemoryLayer_BeforeWithRedis_Throws()
        {
            MammothCacheBuilder builder = new(new ServiceCollection());

            InvalidOperationException error = Assert.Throws<InvalidOperationException>(() => builder.WithMemoryLayer());

            Assert.Contains("WithRedis", error.Message);
        }

        [Fact]
        public void WithMemoryLayer_UsesTheApplicationsMemoryCache()
        {
            ServiceCollection services = ServicesWithRedis();
            services.AddMemoryCache(options => options.CompactionPercentage = 0.5);
            services.AddMammothCache(cache => cache.WithRedis().WithMemoryLayer());
            ServiceProvider provider = services.BuildServiceProvider();

            provider.GetRequiredService<ICache>();

            Assert.Single(services, x => x.ServiceType == typeof(IMemoryCache));
            Assert.Equal(0.5, provider.GetRequiredService<IOptions<MemoryCacheOptions>>().Value.CompactionPercentage);
            Assert.Same(provider.GetRequiredService<IMemoryCache>(), provider.GetRequiredService<InMemoryCacheDecorator>().Cache);
        }

        [Fact]
        public void WithMemoryLayer_KeyPrefix_StillAppliesInRedis()
        {
            ServiceProvider provider = ServicesWithRedis().AddMammothCache(cache => cache.WithRedis(redis => redis.KeyPrefix = "my-app:").WithMemoryLayer()).BuildServiceProvider();

            provider.GetRequiredService<ICache>().Contains("customer");

            _redis.Database.Verify(x => x.KeyExists("my-app:customer", CommandFlags.None), Times.Once);
        }

        [Fact]
        public void WithMemoryLayer_ThenWithRedisAgain_GoesBackToPlainRedis()
        {
            ServiceProvider provider = ServicesWithRedis().AddMammothCache(cache => cache.WithRedis().WithMemoryLayer().WithRedis()).BuildServiceProvider();

            Assert.IsType<RedisCacheDecorator>(provider.GetRequiredService<ICache>());
        }

        [Fact]
        public void WithMemoryLayer_ThenWithInMemory_GoesToMemoryOnly()
        {
            ServiceProvider provider = ServicesWithRedis().AddMammothCache(cache => cache.WithRedis().WithMemoryLayer().WithInMemory()).BuildServiceProvider();

            Assert.IsType<InMemoryCacheDecorator>(provider.GetRequiredService<ICache>());
        }

        [Fact]
        public void WithMemoryLayer_NullBuilder_Throws()
        {
            Assert.Throws<ArgumentNullException>(() => RedisCacheBuilderExtensions.WithMemoryLayer(null!));
        }
    }
}
