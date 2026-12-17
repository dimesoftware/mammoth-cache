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

This project provides a framework agnostic `ICache` interface with methods such as `Set<T>`, `Get<T>` and `Remove`, and implementations of it: `InMemoryCacheDecorator` on top of `IMemoryCache`, `RedisCacheDecorator` on top of StackExchange.Redis, and `LayeredCacheDecorator`, a memory cache in front of Redis that stays in step across servers.

The primary goal of this project is to decorate existing caching frameworks and abstract the underlying implementations, which may vary greatly. For instance, during development, you may want to use an **in-memory** cache. However, this rarely suffices for production purposes, where you might want to consider **Redis**, just to name one.

Without having to redesign the application, you can create a wrapper of your preferred caching framework and inject it into the application with the `ICache` interface.

## Installation

Add the provider the application uses. Each one brings `AddMammothCache` and the `ICache` interface with it:

```
dotnet add package MammothCache.InMemory
dotnet add package MammothCache.Redis
```

A class library that only reads and writes the cache needs nothing more than the base package, `MammothCache`.

## Getting started

Choose the cache once at startup with `AddMammothCache`, then inject `ICache` wherever it is used. Values are stored as JSON, so anything System.Text.Json can serialize can be cached.

### In memory

```csharp
builder.Services.AddMammothCache(cache => cache.WithInMemory());
```

### Redis

```csharp
builder.Services.AddMammothCache(cache => cache.WithRedis(builder.Configuration.GetConnectionString("Redis")!));
```

with a connection string in `appsettings.json`:

```json
{
  "ConnectionStrings": {
    "Redis": "localhost:6379"
  }
}
```

The connection opens on first use. When the application already registers an `IConnectionMultiplexer`, MammothCache uses that one; `cache.WithRedis()` without a connection string requires it.

### A memory cache in front of Redis

With several servers, a memory cache in front of Redis saves a round trip per read:

```csharp
builder.Services.AddMammothCache(cache => cache.WithRedis(builder.Configuration.GetConnectionString("Redis")!).WithMemoryLayer());
```

Reads come from memory when they can; a miss reads Redis and keeps a copy. Every write and removal goes to both, and Redis pub/sub tells the other servers to reload or drop their copy. A copy expires when the Redis entry does. Removing by prefix is not available in this setup, because a memory cache cannot list its keys.

### In memory during development, Redis in production

Only the registration changes; the code that uses `ICache` stays the same.

```csharp
builder.Services.AddMammothCache(cache =>
{
    if (builder.Environment.IsDevelopment())
        cache.WithInMemory();
    else
        cache.WithRedis(builder.Configuration.GetConnectionString("Redis")!).WithMemoryLayer();
});
```

### Options

```csharp
builder.Services.AddMammothCache(cache => cache.WithRedis(connectionString, redis => redis.KeyPrefix = "my-app:"));
```

`KeyPrefix` keeps the keys of applications that share one Redis apart. Every read, write and removal goes through it.

The in-memory cache and the memory layer use the application's `IMemoryCache`, so options set with `builder.Services.AddMemoryCache(...)` apply to them. Leave `SizeLimit` unset: MammothCache entries carry no size.

### Your own cache

Any `ICache` implementation can be registered the same way:

```csharp
builder.Services.AddMammothCache(cache => cache.WithCache<MyCache>());
builder.Services.AddMammothCache(cache => cache.WithCache(sp => new MyCache(sp.GetRequiredService<MyDependency>())));
```

`ICache` is registered once per application; a later `With...` call replaces the earlier one.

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

| Call | In memory | Redis, with or without a memory layer |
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

Removing by prefix scans the keys of every Redis server, so keep it for maintenance rather than hot paths. The in-memory cache and the memory layer do not support it and throw `NotSupportedException`.

## Without dependency injection

The decorators are plain classes:

```csharp
ICache memory = new InMemoryCacheDecorator(new MemoryCache(new MemoryCacheOptions()));
ICache redis = new RedisCacheDecorator(ConnectionMultiplexer.Connect("localhost:6379"), new RedisCacheOptions { KeyPrefix = "my-app:" });
ICache layered = new LayeredCacheDecorator(new InMemoryCacheDecorator(new MemoryCache(new MemoryCacheOptions())), new RedisCacheDecorator(ConnectionMultiplexer.Connect("localhost:6379")));
```

Create one `LayeredCacheDecorator` per process: each instance subscribes to the invalidation channel.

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
