# MammothCache.Redis

The [MammothCache](https://www.nuget.org/packages/MammothCache) `ICache` on top of StackExchange.Redis. Values are stored as JSON strings.

## Setup

```
dotnet add package MammothCache.Redis
```

```csharp
builder.Services.AddMammothCache(cache => cache.WithRedis(builder.Configuration.GetConnectionString("Redis")!));
```

Inject `ICache` wherever the cache is used. The connection opens on first use; when the application already registers an `IConnectionMultiplexer`, that one is used, and `cache.WithRedis()` without a connection string requires it.

```csharp
builder.Services.AddMammothCache(cache => cache.WithRedis(connectionString, redis => redis.KeyPrefix = "my-app:"));
```

`KeyPrefix` keeps the keys of applications that share one Redis apart.

## A memory cache in front of Redis

```csharp
builder.Services.AddMammothCache(cache => cache.WithRedis(connectionString).WithMemoryLayer());
```

Reads come from memory when they can. Every write and removal goes to both, and Redis pub/sub tells the other servers to reload or drop their copy, which expires when the Redis entry does. Removing by prefix is not available in this setup.

## Expiry

- `SetAsync(key, value)`: kept until removed.
- `SetAsync(key, value, TimeSpan expiry)`: kept for `expiry`.
- `SetAsync(key, value, DateTimeOffset expiresAt)`: kept until `expiresAt`; a moment in the past removes the key.

## Beyond ICache

- `RemoveAsync("customers:", exactMatch: false)` removes every key starting with `customers:`.
- `Subscribe` and `PublishAsync` carry invalidation messages between servers, and `GetRawWithExpiryAsync` returns an entry with the moment it expires.

## More

Expiry, removing by prefix, prefixed keys, a memory cache in front of Redis and testing: see the [full guide](https://github.com/dimesoftware/mammoth-cache#readme).

## License

[![License](http://img.shields.io/:license-mit-brightgreen.svg?style=flat-square)](http://badges.mit-license.org)
