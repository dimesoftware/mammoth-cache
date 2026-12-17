using System.Net;
using Moq;
using StackExchange.Redis;

namespace MammothCache.Redis.Tests
{
    public sealed class RedisHarness
    {
        public RedisHarness()
        {
            Database.SetupGet(x => x.Database).Returns(3);
            Redis.Setup(x => x.GetDatabase(It.IsAny<int>(), It.IsAny<object>())).Returns(Database.Object);
            Redis.Setup(x => x.GetSubscriber(It.IsAny<object>())).Returns(Subscriber.Object);
        }

        public Mock<IDatabase> Database { get; } = new();

        public Mock<ISubscriber> Subscriber { get; } = new();

        public Mock<IConnectionMultiplexer> Redis { get; } = new();

        public RedisCacheDecorator Cache() => new(Redis.Object);

        public RedisCacheDecorator PrefixedCache() => new PrefixedRedisCacheDecorator(Redis.Object);

        public Mock<IServer> AddServer(int port, params string[] keys)
        {
            DnsEndPoint endpoint = new("redis", port);
            Mock<IServer> server = new();
            server.Setup(x => x.Keys(It.IsAny<int>(), It.IsAny<RedisValue>(), It.IsAny<int>(), It.IsAny<long>(), It.IsAny<int>(), It.IsAny<CommandFlags>()))
                .Returns(keys.Select(x => new RedisKey(x)));

            EndPoint[] endpoints = [.. Endpoints, endpoint];
            Endpoints = endpoints;
            Redis.Setup(x => x.GetEndPoints(It.IsAny<bool>())).Returns(endpoints);
            Redis.Setup(x => x.GetServer(endpoint, It.IsAny<object>())).Returns(server.Object);
            return server;
        }

        private EndPoint[] Endpoints { get; set; } = [];
    }
}
