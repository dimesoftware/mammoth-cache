# MammothCache

A framework agnostic `ICache` interface: one API for reading and writing a cache, whatever is underneath.

The code that uses the cache references this package. The project that wires up the application adds a provider:

- [MammothCache.InMemory](https://www.nuget.org/packages/MammothCache.InMemory) on top of `IMemoryCache`
- [MammothCache.Redis](https://www.nuget.org/packages/MammothCache.Redis) on top of StackExchange.Redis, optionally with a memory cache in front

```csharp
builder.Services.AddMammothCache(cache => cache.WithRedis(connectionString).WithMemoryLayer());
```

## Usage

```csharp
public sealed class CustomerService(ICache cache, ICustomerRepository repository)
{
    public async Task<List<Customer>> GetAllAsync()
    {
        List<Customer>? customers = await cache.GetAsync<List<Customer>>("customers");
        if (customers is not null)
            return customers;

        customers = await repository.GetAllAsync();
        await cache.SetAsync("customers", customers, DateTimeOffset.UtcNow.AddMinutes(5));
        return customers;
    }
}
```

`SetAsync` takes no expiry, a `TimeSpan` (sliding in memory) or a `DateTimeOffset` (a fixed moment). `RemoveAsync` removes one key or several.

## More

Expiry, removing by prefix, prefixed keys, a memory cache in front of Redis and testing: see the [full guide](https://github.com/dimesoftware/mammoth-cache#readme).

## License

[![License](http://img.shields.io/:license-mit-brightgreen.svg?style=flat-square)](http://badges.mit-license.org)
