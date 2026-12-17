<div align="center">
    <picture>
        <source media="(prefers-color-scheme: dark)" srcset="assets/logo-dark.png" />
        <img src="assets/logo.png" height="300" alt="Mammoth Cache" />
    </picture>
</div>

<div align="center">
    <i>Because elephantidae never forget</i>
</div>

<div>&nbsp;</div>
<div align="center">
    <img src="http://img.shields.io/:license-mit-brightgreen.svg?style=flat-square" />
</div>

<div align="center">
    <h1>Mammoth Cache</h1>
</div>

A caching library that provides mammoth-sized caching capabilities, just like the extinct mammoth.

More seriously though, this library is mostly a decorator that decorates existing caching frameworks and exposes a single API.

## About this project

This project provides a framework agnostic `ICache` interface with methods such as `Set<T>`, `Get<T>` and `Remove`, and implementations of it: `InMemoryCacheDecorator` on top of `IMemoryCache`, and `RedisCacheDecorator` on top of StackExchange.Redis.

The primary goal of this project is to decorate existing caching frameworks and abstract the underlying implementations, which may vary greatly. For instance, during development, you may want to use an **in-memory** cache. However, this rarely suffices for production purposes, where you might want to consider **Redis**, just to name one.

Without having to redesign the application, you can create a wrapper of your preferred caching framework and inject it into the application with the `ICache` interface.

## Installation

The code that reads and writes the cache only needs the base package:

```
dotnet add package MammothCache
```

The project that wires up the application adds the provider it uses:

```
dotnet add package MammothCache.InMemory
dotnet add package MammothCache.Redis
```

## Getting started

Values are stored as JSON, so anything System.Text.Json can serialize can be cached. Register one `ICache` and inject it wherever the cache is used.

### In memory

```csharp
using MammothCache;
using Microsoft.Extensions.Caching.Memory;

builder.Services.AddMemoryCache();
builder.Services.AddSingleton<ICache>(sp => new InMemoryCacheDecorator(sp.GetRequiredService<IMemoryCache>()));
```

### Redis

```csharp
using MammothCache;
using StackExchange.Redis;

builder.Services.AddSingleton<IConnectionMultiplexer>(_ => ConnectionMultiplexer.Connect(builder.Configuration.GetConnectionString("Redis")!));
builder.Services.AddSingleton<ICache, RedisCacheDecorator>();
```

with a connection string in `appsettings.json`:

```json
{
  "ConnectionStrings": {
    "Redis": "localhost:6379"
  }
}
```

### In memory during development, Redis in production

Only the registration changes; the code that uses `ICache` stays the same.

```csharp
if (builder.Environment.IsDevelopment())
{
    builder.Services.AddMemoryCache();
    builder.Services.AddSingleton<ICache>(sp => new InMemoryCacheDecorator(sp.GetRequiredService<IMemoryCache>()));
}
else
{
    builder.Services.AddSingleton<IConnectionMultiplexer>(_ => ConnectionMultiplexer.Connect(builder.Configuration.GetConnectionString("Redis")!));
    builder.Services.AddSingleton<ICache, RedisCacheDecorator>();
}
```

### Using the cache

A typical read: try the cache, load on a miss, keep the result for a while. Remove the entry when the data changes.

```csharp
public sealed class CustomerService(ICache cache, ICustomerRepository repository)
{
    private const string Key = "customers";

    public async Task<List<Customer>> GetAllAsync()
    {
        List<Customer>? customers = await cache.GetAsync<List<Customer>>(Key);
        if (customers is not null)
            return customers;

        customers = await repository.GetAllAsync();
        await cache.SetAsync(Key, customers, DateTimeOffset.UtcNow.AddMinutes(5));
        return customers;
    }

    public async Task SaveAsync(Customer customer)
    {
        await repository.SaveAsync(customer);
        await cache.RemoveAsync(Key);
    }
}
```

A miss returns the type's default value: `null` for a class, `0` for an `int`.

## Expiry

| Call | In memory | Redis |
| --- | --- | --- |
| `SetAsync(key, value)` | Kept until removed | Kept until removed |
| `SetAsync(key, value, TimeSpan expiry)` | Kept until it has not been read for `expiry` | Kept for `expiry` |
| `SetAsync(key, value, DateTimeOffset expiresAt)` | Kept until `expiresAt`, however often it is read | Kept until `expiresAt` |

Use `expiresAt` when the data must be refreshed on a schedule: a sliding expiry on a key that is read all the time never expires. A moment in the past removes the entry.

## Removing entries

```csharp
await cache.RemoveAsync("customers");                         // one key
await cache.RemoveAsync(["customers", "orders"]);             // several keys
await cache.RemoveAsync("customers:", exactMatch: false);     // every key starting with "customers:" (Redis only)
```

Removing by prefix scans the keys of every Redis server, so keep it for maintenance rather than hot paths. The in-memory cache does not support it and throws `NotSupportedException`.

## Prefixing keys

Several applications sharing one Redis keep their keys apart by overriding `GetKey`:

```csharp
public sealed class MyAppCache(IConnectionMultiplexer redis) : RedisCacheDecorator(redis)
{
    protected override string GetKey(string key) => $"my-app:{key}";
}

builder.Services.AddSingleton<ICache, MyAppCache>();
```

Every read, write and removal goes through `GetKey`, including removal by prefix.

## A memory cache in front of Redis

With several servers, a memory cache in front of Redis saves a round trip per read, but each server must drop its copy when another one changes the entry. `RedisCacheDecorator` has a pub/sub channel for that, and `GetRawWithExpiryAsync` returns an entry with the moment it expires, so the memory copy expires with Redis.

```csharp
public sealed class LayeredCache
{
    private const string Channel = "cache-invalidation";
    private readonly InMemoryCacheDecorator _memory;
    private readonly RedisCacheDecorator _redis;

    public LayeredCache(InMemoryCacheDecorator memory, RedisCacheDecorator redis)
    {
        _memory = memory;
        _redis = redis;
        _redis.Subscribe(Channel, key => _ = RefreshAsync(key));
    }

    public async Task<T?> GetAsync<T>(string key)
        => _memory.Contains(key) ? _memory.Get<T>(key) : await _redis.GetAsync<T>(key);

    public async Task SetAsync<T>(string key, T value, DateTimeOffset expiresAt)
    {
        await _memory.SetAsync(key, value, expiresAt);
        await _redis.SetAsync(key, value, expiresAt);
        await _redis.PublishAsync(Channel, key);
    }

    public async Task RemoveAsync(string key)
    {
        await _memory.RemoveAsync(key);
        await _redis.RemoveAsync(key);
        await _redis.PublishAsync(Channel, key);
    }

    private async Task RefreshAsync(string key)
    {
        RawCacheEntry entry = await _redis.GetRawWithExpiryAsync(key);
        if (string.IsNullOrEmpty(entry.Value))
            _memory.Remove(key);
        else if (entry.ExpiresAt is DateTimeOffset expiresAt)
            _memory.SetRaw(key, entry.Value, expiresAt);
        else
            _memory.SetRaw(key, entry.Value);
    }
}
```

Register it once per process, so it subscribes once:

```csharp
builder.Services.AddMemoryCache();
builder.Services.AddSingleton<IConnectionMultiplexer>(_ => ConnectionMultiplexer.Connect(builder.Configuration.GetConnectionString("Redis")!));
builder.Services.AddSingleton(sp => new InMemoryCacheDecorator(sp.GetRequiredService<IMemoryCache>()));
builder.Services.AddSingleton<RedisCacheDecorator>();
builder.Services.AddSingleton<LayeredCache>();
```

## Testing

Code that depends on `ICache` can be tested with the in-memory decorator, no Redis needed:

```csharp
ICache cache = new InMemoryCacheDecorator(new MemoryCache(new MemoryCacheOptions()));
CustomerService service = new(cache, repository);
```

## Build and Test

- `dotnet build src/MammothCache.slnx`
- `dotnet test src/MammothCache.slnx`

The integration tests need a Redis at `localhost:6379`, or the connection string in `MAMMOTHCACHE_REDIS`. Without one, skip them with `--filter "Category!=Integration"`.

## Releasing

Publishing a GitHub release pushes the packages to nuget.org: tag `v2.1.0` releases every package, `MammothCache.Redis/v2.1.0` only that one. See `.github/workflows/publish.yml`.

## Contributing

Pull requests are welcome. For major changes, please open an issue first to discuss what you would like to change.
Please make sure to update tests as appropriate.

# License

[![License](http://img.shields.io/:license-mit-brightgreen.svg?style=flat-square)](http://badges.mit-license.org)
