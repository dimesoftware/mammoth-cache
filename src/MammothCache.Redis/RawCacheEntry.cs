using System;

namespace MammothCache
{
    /// <summary>
    /// The stored text of a cache entry and the moment it expires.
    /// </summary>
    /// <param name="Value">The stored text, or null when there is no entry</param>
    /// <param name="ExpiresAt">The moment the entry expires, or null when it never expires</param>
    public sealed record RawCacheEntry(string Value, DateTimeOffset? ExpiresAt);
}
