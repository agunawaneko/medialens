using System;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;

namespace Jellyfin.Plugin.WokeJellyfinPro.Middleware;

/// <summary>
/// Injects the WokeJellyfinPro browser script into Jellyfin Web's index page.
/// Served locally by the plugin, so no external file transformation plugin is
/// needed. The script only calls authenticated plugin endpoints.
/// </summary>
public sealed class WebInjectionMiddleware
{
    private const string ScriptMarker = "WokeJellyfinPro/ClientScript";
    private readonly RequestDelegate _next;

    /// <summary>
    /// Initializes a new instance of the <see cref="WebInjectionMiddleware"/> class.
    /// </summary>
    /// <param name="next">Next delegate.</param>
    public WebInjectionMiddleware(RequestDelegate next)
    {
        _next = next;
    }

    /// <summary>
    /// Processes a request.
    /// </summary>
    /// <param name="context">HTTP context.</param>
    /// <returns>A task.</returns>
    public async Task InvokeAsync(HttpContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        var path = context.Request.Path.Value ?? string.Empty;
        var isIndex = path.Equals("/", StringComparison.OrdinalIgnoreCase)
            || path.Equals("/web", StringComparison.OrdinalIgnoreCase)
            || path.Equals("/web/", StringComparison.OrdinalIgnoreCase)
            || path.Equals("/web/index.html", StringComparison.OrdinalIgnoreCase);

        if (!HttpMethods.IsGet(context.Request.Method) || !isIndex)
        {
            await _next(context).ConfigureAwait(false);
            return;
        }

        // Prevent downstream response compression from compressing the HTML
        // into the buffer; compressed bytes decoded as UTF-8 become mojibake
        // and break the Jellyfin web UI when the plugin is installed.
        context.Request.Headers.Remove("Accept-Encoding");

        // Browsers revalidate the web index with If-Modified-Since/If-None-Match.
        // Jellyfin then answers 304 with no body, so the browser keeps the copy
        // it already cached - which has no injected script tag, because it was
        // cached before the plugin was installed. Dropping the conditional
        // headers forces a full 200 response so the script is always injected.
        context.Request.Headers.Remove("If-Modified-Since");
        context.Request.Headers.Remove("If-None-Match");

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
        if (contentType is not null && !contentType.Contains("text/html", StringComparison.OrdinalIgnoreCase))
        {
            buffer.Seek(0, SeekOrigin.Begin);
            await buffer.CopyToAsync(originalBody, context.RequestAborted).ConfigureAwait(false);
            return;
        }

        // Defensive: if the body is still compressed, pass it through untouched
        // instead of decoding binary as UTF-8 (which corrupts the page).
        if (context.Response.Headers.ContainsKey("Content-Encoding"))
        {
            buffer.Seek(0, SeekOrigin.Begin);
            await buffer.CopyToAsync(originalBody, context.RequestAborted).ConfigureAwait(false);
            return;
        }

        var html = Encoding.UTF8.GetString(buffer.ToArray());
        if (html.Contains(ScriptMarker, StringComparison.OrdinalIgnoreCase))
        {
            await WriteAsync(originalBody, Encoding.UTF8.GetBytes(html), context.RequestAborted).ConfigureAwait(false);
            return;
        }

        var basePath = context.Request.PathBase.HasValue ? context.Request.PathBase.Value : string.Empty;
        var scriptUrl = $"{basePath}/WokeJellyfinPro/ClientScript";
        var tag = $"<script src=\"{scriptUrl}\" defer></script>";

        var closingIndex = html.LastIndexOf("</body>", StringComparison.OrdinalIgnoreCase);
        var injected = closingIndex >= 0
            ? html.Insert(closingIndex, tag)
            : html + tag;

        context.Response.ContentLength = Encoding.UTF8.GetByteCount(injected);
        context.Response.Headers.Remove("Content-Encoding");
        context.Response.Headers.Remove("ETag");
        context.Response.Headers.Remove("Last-Modified");
        await WriteAsync(originalBody, Encoding.UTF8.GetBytes(injected), context.RequestAborted).ConfigureAwait(false);
    }

    private static async Task WriteAsync(Stream body, byte[] bytes, System.Threading.CancellationToken cancellationToken)
    {
        await body.WriteAsync(bytes, cancellationToken).ConfigureAwait(false);
    }
}
