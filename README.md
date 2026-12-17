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

This project provides a framework agnostic `ICache` interface which contains a set of methods such as `Set<T>` and `Get<T>`. The project also includes implementations of the `ICache`, such as the `InMemoryCache` class.

The primary goal of this project is to decorate existing caching frameworks and abstract the underlying implementations, which may vary greatly. For instance, during development, you may want to use an **in-memory** cache. However, this rarely suffices for production purposes, where you might want to consider **Redis**, just to name one. 

Without having to redesign the application, you can create a wrapper of your preferred caching framework and inject it into the application with the `ICache` interface.

## Expiry

`Set<T>(key, value, TimeSpan expiry)` keeps an in-memory entry until it has not been read for that long, and a Redis entry for that long.
`Set<T>(key, value, DateTimeOffset expiresAt)` keeps the entry until that moment in both, however often it is read; a moment in the past removes the entry.

## Build and Test

- `dotnet build src/MammothCache.slnx`
- `dotnet test src/MammothCache.slnx`

The integration tests need a Redis at `localhost:6379`, or the connection string in `MAMMOTHCACHE_REDIS`. Without one, skip them with `--filter "Category!=Integration"`.

## Releasing

Publishing a GitHub release pushes the packages to nuget.org: tag `v2.1.0` releases every package, `MammothCache.Redis/v2.1.0` only that one. See `.github/workflows/publish.yml`.

## Installation

`dotnet add package MammothCache`

## Contributing

Pull requests are welcome. For major changes, please open an issue first to discuss what you would like to change.
Please make sure to update tests as appropriate.

# License

[![License](http://img.shields.io/:license-mit-brightgreen.svg?style=flat-square)](http://badges.mit-license.org)
