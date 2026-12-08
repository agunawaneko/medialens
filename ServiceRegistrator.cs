using Jellyfin.Plugin.MediaLens.Middleware;
using Jellyfin.Plugin.MediaLens.Services;
using MediaBrowser.Controller;
using MediaBrowser.Controller.Plugins;
using Microsoft.Extensions.DependencyInjection;

namespace Jellyfin.Plugin.MediaLens;

/// <summary>
/// Registers plugin services.
/// </summary>
public class ServiceRegistrator : IPluginServiceRegistrator
{
    /// <summary>
    /// Name of the HTTP client used for all MediaLens requests.
    /// </summary>
    public const string HttpClientName = "MediaLens";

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
        serviceCollection.AddSingleton<Microsoft.AspNetCore.Hosting.IStartupFilter, MediaLensImageStartupFilter>();
    }
}
