namespace MammothCache.Extensions.DependencyInjection.Tests
{
    public class FakeCache : ICache
    {
        public T Get<T>(string key) => default!;

        public Task<T> GetAsync<T>(string key) => Task.FromResult<T>(default!);

        public bool Contains(string key) => false;

        public Task<bool> ContainsAsync(string key) => Task.FromResult(false);

        public void Set<T>(string key, T value, TimeSpan? expiry = null) { }

        public Task SetAsync<T>(string key, T value, TimeSpan? expiry = null) => Task.CompletedTask;

        public void Set<T>(string key, T value, DateTimeOffset expiresAt) { }

        public Task SetAsync<T>(string key, T value, DateTimeOffset expiresAt) => Task.CompletedTask;

        public void Remove(string key, bool exactMatch = true) { }

        public Task RemoveAsync(string key, bool exactMatch = true) => Task.CompletedTask;

        public Task RemoveAsync(IEnumerable<string> keys) => Task.CompletedTask;
    }

    public class OtherFakeCache : FakeCache
    {
    }

    public class CacheWithDependency(Dependency dependency) : FakeCache
    {
        public Dependency Dependency { get; } = dependency;
    }

    public class Dependency
    {
    }
}
