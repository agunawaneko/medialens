using System;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Jellyfin.Plugin.WokeJellyfinPro;
using Jellyfin.Plugin.WokeJellyfinPro.Services;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Library;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;

namespace Jellyfin.Plugin.WokeJellyfinPro.Middleware;

/// <summary>
/// Middleware that burns WokeJellyfinPro score badges into poster images for native clients.
/// </summary>
public sealed class ImageOverlayMiddleware
{
    private static readonly Regex ImagePathRegex = new(
        @"^/Items/(?<id>[0-9a-fA-F-]{32,36})/Images/(?<type>Primary|Thumb|Backdrop)(?:/|$)",
        RegexOptions.Compiled | RegexOptions.IgnoreCase);

    private readonly RequestDelegate _next;
    private readonly ILibraryManager _libraryManager;
    private readonly IWokeScoreService _scoreService;
    private readonly IImageOverlayService _overlayService;
    private readonly IImageCacheService _imageCache;
    private readonly ILogger<ImageOverlayMiddleware> _logger;

    /// <summary>
    /// Initializes a new instance of the <see cref="ImageOverlayMiddleware"/> class.
    /// </summary>
    /// <param name="next">Next delegate.</param>
    /// <param name="libraryManager">Library manager.</param>
    /// <param name="scoreService">Score service.</param>
    /// <param name="overlayService">Overlay service.</param>
    /// <param name="imageCache">Image cache.</param>
    /// <param name="logger">Logger.</param>
    public ImageOverlayMiddleware(
        RequestDelegate next,
        ILibraryManager libraryManager,
        IWokeScoreService scoreService,
        IImageOverlayService overlayService,
        IImageCacheService imageCache,
        ILogger<ImageOverlayMiddleware> logger)
    {
        _next = next;
        _libraryManager = libraryManager;
        _scoreService = scoreService;
        _overlayService = overlayService;
        _imageCache = imageCache;
        _logger = logger;
    }

    /// <summary>
    /// Processes an HTTP request.
    /// </summary>
    /// <param name="context">HTTP context.</param>
    /// <returns>A task.</returns>
    public async Task InvokeAsync(HttpContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        var config = Plugin.Instance?.Configuration;
        if (config is null
            || !config.EnablePosterOverlay
            || !HttpMethods.IsGet(context.Request.Method)
            || string.IsNullOrWhiteSpace(config.SubscriptionApiKey))
        {
            await _next(context).ConfigureAwait(false);
            return;
        }

        var path = context.Request.Path.Value;
        var match = path is null ? null : ImagePathRegex.Match(path);
        if (match is null || !match.Success)
        {
            await _next(context).ConfigureAwait(false);
            return;
        }

        var imageType = match.Groups["type"].Value;
        if (!IsImageTypeEnabled(config, imageType))
        {
            await _next(context).ConfigureAwait(false);
            return;
        }

        if (!Guid.TryParse(match.Groups["id"].Value, out var itemId))
        {
            await _next(context).ConfigureAwait(false);
            return;
        }

        var item = _libraryManager.GetItemById(itemId);
        if (item is null)
        {
            await _next(context).ConfigureAwait(false);
            return;
        }

        Jellyfin.Plugin.WokeJellyfinPro.Controllers.WokeScoreResponse? score;
        try
        {
            score = await _scoreService.GetScoreAsync(item, context.RequestAborted).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "WokeJellyfinPro overlay: score lookup failed for {ItemId}", itemId);
            await _next(context).ConfigureAwait(false);
            return;
        }

        var found = score?.Found == true && score.Score.HasValue;
        if (!found && !config.ShowUnscored)
        {
            await _next(context).ConfigureAwait(false);
            return;
        }

        var imageTag = context.Request.Query["tag"].ToString();
        var cacheKey = BuildCacheKey(item, imageType, imageTag, score, config);
        if (_imageCache.TryGet(cacheKey, out var cachedBytes) && cachedBytes is not null)
        {
            context.Response.ContentType = IsPng(cachedBytes) ? "image/png" : "image/jpeg";
            context.Response.ContentLength = cachedBytes.Length;
            context.Response.Headers["X-WokeJellyfinPro-Overlay"] = "cached";
            await context.Response.Body.WriteAsync(cachedBytes, context.RequestAborted).ConfigureAwait(false);
            return;
        }

        context.Request.Headers.Remove("Accept-Encoding");
        context.Request.Headers.Remove("Range");
        context.Request.Headers.Remove("If-Range");
        context.Request.Headers.Remove("If-None-Match");
        context.Request.Headers.Remove("If-Modified-Since");

        var originalBody = context.Response.Body;
        using var buffer = new MemoryStream();
        context.Response.Body = buffer;

        try
        {
            await _next(context).ConfigureAwait(false);
        }
        catch
        {
            context.Response.Body = originalBody;
            throw;
        }

        context.Response.Body = originalBody;

        if (context.Response.StatusCode != StatusCodes.Status200OK || buffer.Length == 0)
        {
            buffer.Seek(0, SeekOrigin.Begin);
            await buffer.CopyToAsync(originalBody, context.RequestAborted).ConfigureAwait(false);
            return;
        }

        var contentType = context.Response.ContentType;
        if (contentType is not null && !contentType.Contains("image", StringComparison.OrdinalIgnoreCase))
        {
            buffer.Seek(0, SeekOrigin.Begin);
            await buffer.CopyToAsync(originalBody, context.RequestAborted).ConfigureAwait(false);
            return;
        }

        var sourceBytes = buffer.ToArray();
        byte[]? rendered;
        try
        {
            rendered = _overlayService.Overlay(sourceBytes, score, config);
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "WokeJellyfinPro overlay: render failed for {ItemId}", itemId);
            rendered = null;
        }

        if (rendered is null || rendered.Length == 0)
        {
            await originalBody.WriteAsync(sourceBytes, context.RequestAborted).ConfigureAwait(false);
            return;
        }

        var ttlMinutes = Math.Max(1, config.CacheMinutes);
        _imageCache.Store(cacheKey, rendered, TimeSpan.FromMinutes(ttlMinutes));

        context.Response.Headers.Remove("ETag");
        context.Response.Headers.Remove("Last-Modified");
        context.Response.Headers.Remove("Accept-Ranges");
        context.Response.Headers["X-WokeJellyfinPro-Overlay"] = "applied";
        if (string.IsNullOrWhiteSpace(contentType))
        {
            context.Response.ContentType = IsPng(rendered) ? "image/png" : "image/jpeg";
        }

        context.Response.ContentLength = rendered.Length;
        await originalBody.WriteAsync(rendered, context.RequestAborted).ConfigureAwait(false);
    }

    private static bool IsPng(byte[] bytes)
    {
        return bytes.Length >= 8
            && bytes[0] == 0x89
            && bytes[1] == 0x50
            && bytes[2] == 0x4E
            && bytes[3] == 0x47;
    }

    /// <summary>
    /// Backdrops are never touched unless explicitly enabled; thumbnails are opt-in; posters are on by default.
    /// </summary>
    /// <param name="config">Plugin configuration.</param>
    /// <param name="imageType">Image type from the request path (Primary, Thumb or Backdrop).</param>
    /// <returns>True when the image type may be overlaid.</returns>
    private static bool IsImageTypeEnabled(PluginConfiguration config, string imageType)
    {
        if (string.Equals(imageType, "Backdrop", StringComparison.OrdinalIgnoreCase))
        {
            return config.OverlayBackdrop;
        }

        if (string.Equals(imageType, "Thumb", StringComparison.OrdinalIgnoreCase))
        {
            return config.OverlayThumb;
        }

        return config.OverlayPrimary;
    }

    private static string BuildCacheKey(BaseItem item, string imageType, string imageTag, Jellyfin.Plugin.WokeJellyfinPro.Controllers.WokeScoreResponse? score, PluginConfiguration config)
    {
        var scorePart = score?.Found == true && score.Score.HasValue
            ? score.Score.Value.ToString(CultureInfo.InvariantCulture)
            : (config.ShowUnscored ? "none" : "skip");
        var imdbPart = score?.ImdbScore is double imdb
            ? imdb.ToString("0.#", CultureInfo.InvariantCulture)
            : "-";
        var communityPart = config.ShowImdbScore && score?.CommunityRating is double community
            ? community.ToString("0.#", CultureInfo.InvariantCulture)
            : "-";
        return string.Create(
            CultureInfo.InvariantCulture,
            $"wjp:{item.Id:N}:{imageType}:{imageTag}:{scorePart}:{imdbPart}:{communityPart}:{config.ShowUnscored}");
    }
}
