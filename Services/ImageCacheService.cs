using System;
using System.Collections.Concurrent;

namespace Jellyfin.Plugin.WokeJellyfinPro.Services;

/// <summary>
/// Simple in-memory image cache with TTL.
/// </summary>
public sealed class ImageCacheService : IImageCacheService
{
    private readonly ConcurrentDictionary<string, Entry> _cache = new(StringComparer.Ordinal);

    /// <inheritdoc />
    public bool TryGet(string key, out byte[]? value)
    {
        value = null;
        if (_cache.TryGetValue(key, out var entry) && entry.ExpiresAtUtc > DateTimeOffset.UtcNow)
        {
            value = entry.Value;
            return true;
        }

        if (entry is not null)
        {
            _cache.TryRemove(key, out _);
        }

        return false;
    }

    /// <inheritdoc />
    public void Store(string key, byte[] value, TimeSpan ttl)
    {
        if (ttl <= TimeSpan.Zero)
        {
            return;
        }

        _cache[key] = new Entry(value, DateTimeOffset.UtcNow.Add(ttl));
    }

    private sealed record Entry(byte[] Value, DateTimeOffset ExpiresAtUtc);
}