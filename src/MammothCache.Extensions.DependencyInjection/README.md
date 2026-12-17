# MammothCache.Extensions.DependencyInjection

Registers a [MammothCache](https://www.nuget.org/packages/MammothCache) `ICache` with `AddMammothCache`. The providers bring this package along and add their own choices to it:

- [MammothCache.InMemory](https://www.nuget.org/packages/MammothCache.InMemory): `WithInMemory()`
- [MammothCache.Redis](https://www.nuget.org/packages/MammothCache.Redis): `WithRedis(...)` and `WithMemoryLayer()`

## Usage

```csharp
builder.Services.AddMammothCache(cache => cache.WithRedis(connectionString).WithMemoryLayer());
```

Any other `ICache` implementation registers the same way:

```csharp
builder.Services.AddMammothCache(cache => cache.WithCache<MyCache>());
builder.Services.AddMammothCache(cache => cache.WithCache(sp => new MyCache(sp.GetRequiredService<MyDependency>())));
```

`ICache` is registered once per application; a later `With...` call replaces the earlier one.

## More

See the [full guide](https://github.com/dimesoftware/mammoth-cache#readme).

## License

[![License](http://img.shields.io/:license-mit-brightgreen.svg?style=flat-square)](http://badges.mit-license.org)
