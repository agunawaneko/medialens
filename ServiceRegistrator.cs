using Jellyfin.Plugin.WokeJellyfinPro.Middleware;
using Jellyfin.Plugin.WokeJellyfinPro.Services;
using MediaBrowser.Controller;
using MediaBrowser.Controller.Plugins;
using Microsoft.Extensions.DependencyInjection;

namespace Jellyfin.Plugin.WokeJellyfinPro;

/// <summary>
/// Registers plugin services.
/// </summary>
public class ServiceRegistrator : IPluginServiceRegistrator
{
    /// <summary>
    /// Name of the HTTP client used for all WokeJellyfinPro requests.
    /// </summary>
    public const string HttpClientName = "WokeJellyfinPro";

    /// <inheritdoc />
    public void RegisterServices(IServiceCollection serviceCollection, IServerApplicationHost applicationHost)
    {
        serviceCollection.AddHttpClient(HttpClientName);
        serviceCollection.AddSingleton<IInstallationIdentityService, InstallationIdentityService>();
        serviceCollection.AddSingleton<ISubscriptionService, SubscriptionService>();
        serviceCollection.AddSingleton<IWokeScoreService, WokeScoreService>();
        serviceCollection.AddSingleton<IWokeOverviewService, WokeOverviewService>();
        serviceCollection.AddSingleton<IImageOverlayService, ImageOverlayService>();
        serviceCollection.AddSingleton<IImageCacheService, ImageCacheService>();
        serviceCollection.AddSingleton<Microsoft.AspNetCore.Hosting.IStartupFilter, WokeJellyfinProImageStartupFilter>();
    }
}
