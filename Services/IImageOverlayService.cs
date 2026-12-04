using Jellyfin.Plugin.WokeJellyfinPro.Controllers;

namespace Jellyfin.Plugin.WokeJellyfinPro.Services;

/// <summary>
/// Renders a WokeJellyfinPro badge onto a poster image.
/// </summary>
public interface IImageOverlayService
{
    /// <summary>
    /// Overlays a badge onto the source image bytes.
    /// </summary>
    /// <param name="sourceImage">Original image bytes.</param>
    /// <param name="score">Score to render (may be null or not found).</param>
    /// <param name="config">Plugin configuration.</param>
    /// <returns>Rendered image bytes, or null if rendering failed.</returns>
    byte[]? Overlay(byte[] sourceImage, WokeScoreResponse? score, PluginConfiguration config);
}
