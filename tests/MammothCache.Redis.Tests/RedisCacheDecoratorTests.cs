using System.Text.Json;
using Moq;
using StackExchange.Redis;

namespace MammothCache.Redis.Tests
{
    public class RedisCacheDecoratorTests
    {
        private readonly RedisHarness _redis = new();

        [Fact]
        public void Constructor_UsesTheDefaultDatabase()
        {
            _redis.Cache();

            _redis.Redis.Verify(x => x.GetDatabase(-1, null), Times.Once);
        }

        [Fact]
        public void Get_Hit_Deserializes()
        {
            _redis.Database.Setup(x => x.StringGet("customer", CommandFlags.None)).Returns("{\"Name\":\"Customer 1\"}");

            Assert.Equal("Customer 1", _redis.Cache().Get<Customer>("customer")!.Name);
        }

        [Fact]
        public void Get_Miss_ReturnsDefault()
        {
            _redis.Database.Setup(x => x.StringGet("customer", CommandFlags.None)).Returns(RedisValue.Null);

            Assert.Null(_redis.Cache().Get<Customer>("customer"));
            Assert.Equal(0, _redis.Cache().Get<int>("customer"));
        }

        [Fact]
        public async Task GetAsync_Hit_Deserializes()
        {
            _redis.Database.Setup(x => x.StringGetAsync("customers", CommandFlags.None)).ReturnsAsync("[{\"Name\":\"Customer 1\"},{\"Name\":\"Customer 2\"}]");

            List<Customer>? customers = await _redis.Cache().GetAsync<List<Customer>>("customers");

            Assert.Equal(["Customer 1", "Customer 2"], customers!.Select(x => x.Name));
        }

        [Fact]
        public async Task GetAsync_Miss_ReturnsDefault()
        {
            _redis.Database.Setup(x => x.StringGetAsync("customers", CommandFlags.None)).ReturnsAsync(RedisValue.Null);

            Assert.Null(await _redis.Cache().GetAsync<List<Customer>>("customers"));
        }

        [Fact]
        public async Task GetAsync_InvalidJson_Throws()
        {
            _redis.Database.Setup(x => x.StringGetAsync("customer", CommandFlags.None)).ReturnsAsync("not json");

            await Assert.ThrowsAnyAsync<JsonException>(() => _redis.Cache().GetAsync<Customer>("customer"));
        }

        [Fact]
        public async Task GetRawAsync_Hit_ReturnsTheStoredText()
        {
            _redis.Database.Setup(x => x.StringGetAsync("customer", CommandFlags.None)).ReturnsAsync("{\"Name\":\"Customer 1\"}");

            Assert.Equal("{\"Name\":\"Customer 1\"}", await _redis.Cache().GetRawAsync("customer"));
        }

        [Fact]
        public async Task GetRawAsync_Miss_ReturnsNullOrEmpty()
        {
            _redis.Database.Setup(x => x.StringGetAsync("customer", CommandFlags.None)).ReturnsAsync(RedisValue.Null);

            Assert.True(string.IsNullOrEmpty(await _redis.Cache().GetRawAsync("customer")));
        }

        [Fact]
        public void Contains_AsksRedis()
        {
            _redis.Database.Setup(x => x.KeyExists("customer", CommandFlags.None)).Returns(true);

            Assert.True(_redis.Cache().Contains("customer"));
            Assert.False(_redis.Cache().Contains("missing"));
        }

        [Fact]
        public async Task ContainsAsync_AsksRedis()
        {
            _redis.Database.Setup(x => x.KeyExistsAsync("customer", CommandFlags.None)).ReturnsAsync(true);

            Assert.True(await _redis.Cache().ContainsAsync("customer"));
            Assert.False(await _redis.Cache().ContainsAsync("missing"));
        }

        [Fact]
        public void Set_StoresCompactJsonWithoutNulls()
        {
            _redis.Cache().Set("customer", new Customer { Name = "Customer 1" }, null);

            _redis.Database.Verify(x => x.StringSet("customer", "{\"Name\":\"Customer 1\"}", null, false, When.Always, CommandFlags.None), Times.Once);
        }

        [Fact]
        public void Set_Expiry_IsPassedOn()
        {
            _redis.Cache().Set("customer", new Customer { Name = "Customer 1" }, TimeSpan.FromMinutes(5));

            _redis.Database.Verify(x => x.StringSet("customer", It.IsAny<RedisValue>(), TimeSpan.FromMinutes(5), false, When.Always, CommandFlags.None), Times.Once);
        }

        [Fact]
        public async Task SetAsync_NoExpiry_StoresWithoutTimeToLive()
        {
            await _redis.Cache().SetAsync("customer", new Customer { Name = "Customer 1" });

            _redis.Database.Verify(x => x.StringSetAsync("customer", "{\"Name\":\"Customer 1\"}", null, false, When.Always, CommandFlags.None), Times.Once);
        }

        [Fact]
        public async Task SetAsync_Expiry_IsPassedOn()
        {
            await _redis.Cache().SetAsync("customer", new Customer { Name = "Customer 1" }, TimeSpan.FromSeconds(30));

            _redis.Database.Verify(x => x.StringSetAsync("customer", It.IsAny<RedisValue>(), TimeSpan.FromSeconds(30), false, When.Always, CommandFlags.None), Times.Once);
        }

        [Fact]
        public async Task SetAsync_DoesNotKeepTheExistingTimeToLive()
        {
            await _redis.Cache().SetAsync("customer", 1, TimeSpan.FromSeconds(30));

            _redis.Database.Verify(x => x.StringSetAsync(It.IsAny<RedisKey>(), It.IsAny<RedisValue>(), It.IsAny<TimeSpan?>(), true, It.IsAny<When>(), It.IsAny<CommandFlags>()), Times.Never);
        }

        [Fact]
        public async Task SetAsync_Cycle_IsIgnoredInsteadOfThrowing()
        {
            Customer customer = new() { Name = "Customer 1" };
            customer.Referrer = customer;

            await _redis.Cache().SetAsync("customer", customer);

            _redis.Database.Verify(x => x.StringSetAsync("customer", "{\"Name\":\"Customer 1\"}", null, false, When.Always, CommandFlags.None), Times.Once);
        }

        [Fact]
        public async Task SetAsync_Primitive_StoresItsJson()
        {
            await _redis.Cache().SetAsync("number", 42);
            await _redis.Cache().SetAsync("text", "hello");

            _redis.Database.Verify(x => x.StringSetAsync("number", "42", null, false, When.Always, CommandFlags.None), Times.Once);
            _redis.Database.Verify(x => x.StringSetAsync("text", "\"hello\"", null, false, When.Always, CommandFlags.None), Times.Once);
        }

        [Fact]
        public void Remove_Exact_DeletesTheKey()
        {
            _redis.Cache().Remove("customer");

            _redis.Database.Verify(x => x.KeyDelete("customer", CommandFlags.None), Times.Once);
            _redis.Redis.Verify(x => x.GetEndPoints(It.IsAny<bool>()), Times.Never);
        }

        [Fact]
        public async Task RemoveAsync_Exact_DeletesTheKey()
        {
            await _redis.Cache().RemoveAsync("customer");

            _redis.Database.Verify(x => x.KeyDeleteAsync("customer", CommandFlags.None), Times.Once);
            _redis.Redis.Verify(x => x.GetEndPoints(It.IsAny<bool>()), Times.Never);
        }

        [Fact]
        public void Remove_Wildcard_DeletesEveryMatchingKeyOnEveryServer()
        {
            Mock<IServer> first = _redis.AddServer(6379, "customer:1", "customer:2");
            Mock<IServer> second = _redis.AddServer(6380, "customer:3");

            _redis.Cache().Remove("customer:", exactMatch: false);

            first.Verify(x => x.Keys(3, "customer:*", It.IsAny<int>(), It.IsAny<long>(), It.IsAny<int>(), It.IsAny<CommandFlags>()), Times.Once);
            second.Verify(x => x.Keys(3, "customer:*", It.IsAny<int>(), It.IsAny<long>(), It.IsAny<int>(), It.IsAny<CommandFlags>()), Times.Once);
            _redis.Database.Verify(x => x.KeyDelete("customer:1", CommandFlags.None), Times.Once);
            _redis.Database.Verify(x => x.KeyDelete("customer:2", CommandFlags.None), Times.Once);
            _redis.Database.Verify(x => x.KeyDelete("customer:3", CommandFlags.None), Times.Once);
        }

        [Fact]
        public async Task RemoveAsync_Wildcard_DeletesEveryMatchingKeyOnEveryServer()
        {
            Mock<IServer> first = _redis.AddServer(6379, "customer:1", "customer:2");
            Mock<IServer> second = _redis.AddServer(6380, "customer:3");

            await _redis.Cache().RemoveAsync("customer:", exactMatch: false);

            first.Verify(x => x.Keys(3, "customer:*", It.IsAny<int>(), It.IsAny<long>(), It.IsAny<int>(), It.IsAny<CommandFlags>()), Times.Once);
            second.Verify(x => x.Keys(3, "customer:*", It.IsAny<int>(), It.IsAny<long>(), It.IsAny<int>(), It.IsAny<CommandFlags>()), Times.Once);
            _redis.Database.Verify(x => x.KeyDeleteAsync("customer:1", CommandFlags.None), Times.Once);
            _redis.Database.Verify(x => x.KeyDeleteAsync("customer:2", CommandFlags.None), Times.Once);
            _redis.Database.Verify(x => x.KeyDeleteAsync("customer:3", CommandFlags.None), Times.Once);
        }

        [Fact]
        public async Task RemoveAsync_WildcardWithoutMatches_DeletesNothing()
        {
            _redis.AddServer(6379);

            await _redis.Cache().RemoveAsync("customer:", exactMatch: false);

            _redis.Database.Verify(x => x.KeyDeleteAsync(It.IsAny<RedisKey>(), It.IsAny<CommandFlags>()), Times.Never);
        }

        [Fact]
        public async Task RemoveAsync_Many_DeletesThemInOneCall()
        {
            _redis.AddServer(6379);

            await _redis.Cache().RemoveAsync(["a", "b", "c"]);

            _redis.Database.Verify(x => x.KeyDeleteAsync(It.Is<RedisKey[]>(keys => keys.Select(k => (string)k!).SequenceEqual(new[] { "a", "b", "c" })), CommandFlags.None), Times.Once);
        }

        [Fact]
        public async Task RemoveAsync_ManyWithSeveralServers_DeletesOnce()
        {
            _redis.AddServer(6379);
            _redis.AddServer(6380);

            await _redis.Cache().RemoveAsync(["a", "b"]);

            _redis.Database.Verify(x => x.KeyDeleteAsync(It.IsAny<RedisKey[]>(), It.IsAny<CommandFlags>()), Times.Once);
        }

        [Fact]
        public async Task RemoveAsync_ManyWithoutServersListed_StillDeletes()
        {
            _redis.Redis.Setup(x => x.GetEndPoints(It.IsAny<bool>())).Returns([]);

            await _redis.Cache().RemoveAsync(["a"]);

            _redis.Database.Verify(x => x.KeyDeleteAsync(It.IsAny<RedisKey[]>(), It.IsAny<CommandFlags>()), Times.Once);
        }

        [Fact]
        public async Task RemoveAsync_NoKeys_DoesNotCallRedis()
        {
            await _redis.Cache().RemoveAsync([]);

            _redis.Database.Verify(x => x.KeyDeleteAsync(It.IsAny<RedisKey[]>(), It.IsAny<CommandFlags>()), Times.Never);
        }

        [Theory]
        [InlineData("customer*", "customer\\**")]
        [InlineData("customer?", "customer\\?*")]
        [InlineData("customer[1]", "customer\\[1\\]*")]
        [InlineData("back\\slash", "back\\\\slash*")]
        [InlineData("plain:key", "plain:key*")]
        public async Task RemoveAsync_Wildcard_EscapesGlobCharactersInTheKey(string key, string pattern)
        {
            Mock<IServer> server = _redis.AddServer(6379);

            await _redis.Cache().RemoveAsync(key, exactMatch: false);

            server.Verify(x => x.Keys(It.IsAny<int>(), pattern, It.IsAny<int>(), It.IsAny<long>(), It.IsAny<int>(), It.IsAny<CommandFlags>()), Times.Once);
        }

        [Fact]
        public void Remove_Wildcard_EscapesGlobCharactersInTheKey()
        {
            Mock<IServer> server = _redis.AddServer(6379);

            _redis.Cache().Remove("a*b", exactMatch: false);

            server.Verify(x => x.Keys(It.IsAny<int>(), "a\\*b*", It.IsAny<int>(), It.IsAny<long>(), It.IsAny<int>(), It.IsAny<CommandFlags>()), Times.Once);
        }

        [Fact]
        public async Task SetAsync_ChangingTheReturnedSerializationOptions_DoesNotChangeWhatIsStored()
        {
            RedisCacheDecorator.SerializationOptions.WriteIndented = true;

            await _redis.Cache().SetAsync("customer", new Customer { Name = "Customer 1" });

            _redis.Database.Verify(x => x.StringSetAsync("customer", "{\"Name\":\"Customer 1\"}", null, false, When.Always, CommandFlags.None), Times.Once);
        }

        [Fact]
        public void Subscribe_ListensOnTheLiteralChannel()
        {
            _redis.Cache().Subscribe("cache-invalidation", _ => { });

            _redis.Subscriber.Verify(x => x.Subscribe(It.Is<RedisChannel>(c => c == RedisChannel.Literal("cache-invalidation") && !c.IsPattern), It.IsAny<Action<RedisChannel, RedisValue>>(), CommandFlags.None), Times.Once);
        }

        [Fact]
        public void Subscribe_PassesEachMessageOnAsTheKey()
        {
            Action<RedisChannel, RedisValue>? handler = null;
            _redis.Subscriber
                .Setup(x => x.Subscribe(It.IsAny<RedisChannel>(), It.IsAny<Action<RedisChannel, RedisValue>>(), It.IsAny<CommandFlags>()))
                .Callback<RedisChannel, Action<RedisChannel, RedisValue>, CommandFlags>((_, h, _) => handler = h);
            List<string> received = [];

            _redis.Cache().Subscribe("cache-invalidation", received.Add);
            handler!(RedisChannel.Literal("cache-invalidation"), "customer");
            handler!(RedisChannel.Literal("cache-invalidation"), "orders");

            Assert.Equal(["customer", "orders"], received);
        }

        [Fact]
        public async Task PublishAsync_PublishesTheKeyOnTheLiteralChannel()
        {
            await _redis.Cache().PublishAsync("cache-invalidation", "customer");

            _redis.Subscriber.Verify(x => x.PublishAsync(It.Is<RedisChannel>(c => c == RedisChannel.Literal("cache-invalidation") && !c.IsPattern), "customer", CommandFlags.None), Times.Once);
        }

        [Fact]
        public void SerializationOptions_ReturnsAFreshInstance()
        {
            JsonSerializerOptions first = RedisCacheDecorator.SerializationOptions;
            first.WriteIndented = true;

            Assert.False(RedisCacheDecorator.SerializationOptions.WriteIndented);
        }

        [Fact]
        public async Task SetAsync_RedisFails_Throws()
        {
            _redis.Database
                .Setup(x => x.StringSetAsync(It.IsAny<RedisKey>(), It.IsAny<RedisValue>(), It.IsAny<TimeSpan?>(), It.IsAny<bool>(), It.IsAny<When>(), It.IsAny<CommandFlags>()))
                .ThrowsAsync(new RedisConnectionException(ConnectionFailureType.UnableToConnect, "down"));

            await Assert.ThrowsAsync<RedisConnectionException>(() => _redis.Cache().SetAsync("customer", 1));
        }

        [Fact]
        public async Task GetAsync_RedisFails_Throws()
        {
            _redis.Database.Setup(x => x.StringGetAsync(It.IsAny<RedisKey>(), It.IsAny<CommandFlags>())).ThrowsAsync(new RedisTimeoutException("slow", CommandStatus.Unknown));

            await Assert.ThrowsAsync<RedisTimeoutException>(() => _redis.Cache().GetAsync<Customer>("customer"));
        }
    }
}
