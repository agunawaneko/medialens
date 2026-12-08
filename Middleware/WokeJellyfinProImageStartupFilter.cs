using System;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;

namespace Jellyfin.Plugin.MediaLens.Middleware;

/// <summary>
/// Registers the browser-script injection and poster overlay middleware.
/// </summary>
public sealed class MediaLensImageStartupFilter : IStartupFilter
{
    /// <inheritdoc />
    public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next)
    {
        return app =>
        {
            app.UseMiddleware<WebInjectionMiddleware>();
            app.UseMiddleware<ImageOverlayMiddleware>();
            next(app);
        };
    }
}
