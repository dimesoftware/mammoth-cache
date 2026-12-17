# MammothCache.Redis

The [MammothCache](https://www.nuget.org/packages/MammothCache) `ICache` on top of StackExchange.Redis. Values are stored as JSON strings.

## Setup

```
dotnet add package MammothCache.Redis
```

```csharp
using MammothCache;
using StackExchange.Redis;

builder.Services.AddSingleton<IConnectionMultiplexer>(_ => ConnectionMultiplexer.Connect(builder.Configuration.GetConnectionString("Redis")!));
builder.Services.AddSingleton<ICache, RedisCacheDecorator>();
```

Inject `ICache` wherever the cache is used.

## Expiry

- `SetAsync(key, value)`: kept until removed.
- `SetAsync(key, value, TimeSpan expiry)`: kept for `expiry`.
- `SetAsync(key, value, DateTimeOffset expiresAt)`: kept until `expiresAt`; a moment in the past removes the key.

## Beyond ICache

- `RemoveAsync("customers:", exactMatch: false)` removes every key starting with `customers:`.
- Override `GetKey` to prefix every key, for example per application.
- `Subscribe` and `PublishAsync` carry invalidation messages between servers, and `GetRawWithExpiryAsync` returns an entry with the moment it expires.

## More

Expiry, removing by prefix, prefixed keys, a memory cache in front of Redis and testing: see the [full guide](https://github.com/dimesoftware/mammoth-cache#readme).

## License

[![License](http://img.shields.io/:license-mit-brightgreen.svg?style=flat-square)](http://badges.mit-license.org)
