using System;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;

namespace Jellyfin.Plugin.WokeJellyfinPro.Middleware;

/// <summary>
/// Registers the browser-script injection and poster overlay middleware.
/// </summary>
public sealed class WokeJellyfinProImageStartupFilter : IStartupFilter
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
