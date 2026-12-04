using System;

namespace Jellyfin.Plugin.WokeJellyfinPro.Services;

/// <summary>
/// Caches rendered poster overlay images.
/// </summary>
public interface IImageCacheService
{
    /// <summary>
    /// Tries to get a cached overlay image.
    /// </summary>
    /// <param name="key">Cache key.</param>
    /// <param name="value">Cached bytes.</param>
    /// <returns>True when found and not expired.</returns>
    bool TryGet(string key, out byte[]? value);

    /// <summary>
    /// Stores an overlay image.
    /// </summary>
    /// <param name="key">Cache key.</param>
    /// <param name="value">Image bytes.</param>
    /// <param name="ttl">Time to live.</param>
    void Store(string key, byte[] value, TimeSpan ttl);
}
