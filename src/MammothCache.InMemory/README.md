# MammothCache.InMemory

The [MammothCache](https://www.nuget.org/packages/MammothCache) `ICache` on top of `Microsoft.Extensions.Caching.Memory`. Values are stored as JSON, so a read never hands out the instance that was written.

## Setup

```
dotnet add package MammothCache.InMemory
```

```csharp
using MammothCache;
using Microsoft.Extensions.Caching.Memory;

builder.Services.AddMemoryCache();
builder.Services.AddSingleton<ICache>(sp => new InMemoryCacheDecorator(sp.GetRequiredService<IMemoryCache>()));
```

Inject `ICache` wherever the cache is used.

## Expiry

- `SetAsync(key, value)`: kept until removed.
- `SetAsync(key, value, TimeSpan expiry)`: kept until it has not been read for `expiry`.
- `SetAsync(key, value, DateTimeOffset expiresAt)`: kept until `expiresAt`, however often it is read.

## In tests

```csharp
ICache cache = new InMemoryCacheDecorator(new MemoryCache(new MemoryCacheOptions()));
```

## More

Expiry, removing by prefix, prefixed keys, a memory cache in front of Redis and testing: see the [full guide](https://github.com/dimesoftware/mammoth-cache#readme).

## License

[![License](http://img.shields.io/:license-mit-brightgreen.svg?style=flat-square)](http://badges.mit-license.org)
