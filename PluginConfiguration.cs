using MediaBrowser.Model.Plugins;

namespace Jellyfin.Plugin.WokeJellyfinPro;

/// <summary>
/// Plugin configuration.
///
/// The device secret is deliberately absent: it is stored in a separate,
/// owner-readable installation file so it is never returned by Jellyfin's plugin
/// configuration endpoint or written to normal logs.
/// </summary>
public class PluginConfiguration : BasePluginConfiguration
{
    /// <summary>
    /// Initializes a new instance of the <see cref="PluginConfiguration"/> class.
    /// </summary>
    public PluginConfiguration()
    {
        ScoreApiBaseUrl = "https://wokejelly.nekostash.com";
        SubscriptionApiBaseUrl = "https://wokejelly.nekostash.com";
        SubscriptionApiKey = string.Empty;
        ServerId = string.Empty;
        ConnectionStatus = "unconfigured";
        LastError = string.Empty;
        EnableOnPlayer = false;
        EnableOnItemDetails = false;
        EnableOnGrid = true;
        EnableWokeDescription = false;
        EnablePosterOverlay = true;
        OverlayPrimary = true;
        OverlayThumb = true;
        OverlayBackdrop = false;
        ShowUnscored = false;
        ShowImdbScore = false;
        CardBadgeFontSize = 1;
        BadgeFontSize = 0.9;
        CacheMinutes = 60;
        EntitlementCacheSeconds = 300;
        RequestTimeoutSeconds = 10;
        DiagnosticLogging = false;
    }

    /// <summary>
    /// Gets or sets the base URL of the Woke Score API.
    /// </summary>
    public string ScoreApiBaseUrl { get; set; }

    /// <summary>
    /// Gets or sets the base URL of the subscription management API.
    /// </summary>
    public string SubscriptionApiBaseUrl { get; set; }

    /// <summary>
    /// Gets or sets the WokeJellyfinPro API key (jwk_live_...). Only sent from the Jellyfin server.
    /// </summary>
    public string SubscriptionApiKey { get; set; }

    /// <summary>
    /// Gets or sets the registered server identifier, for display. It is not a credential.
    /// </summary>
    public string ServerId { get; set; }

    /// <summary>
    /// Gets or sets the last known connection status, for the configuration page.
    /// </summary>
    public string ConnectionStatus { get; set; }

    /// <summary>
    /// Gets or sets the last actionable error message, if any.
    /// </summary>
    public string LastError { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether the badge is shown on the video player.
    /// </summary>
    public bool EnableOnPlayer { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether the badge is shown on item detail pages.
    /// </summary>
    public bool EnableOnItemDetails { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether the Wokeometer description is shown above the overview.
    /// </summary>
    public bool EnableWokeDescription { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether the badge is shown on library cards.
    /// </summary>
    public bool EnableOnGrid { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether score badges are burned into poster images.
    /// </summary>
    public bool EnablePosterOverlay { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether primary (poster) images get a burned-in badge.
    /// </summary>
    public bool OverlayPrimary { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether thumbnail images get a burned-in badge. On by default.
    /// </summary>
    public bool OverlayThumb { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether backdrop images get a burned-in badge. Off by default.
    /// </summary>
    public bool OverlayBackdrop { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether unscored titles show an "N/A" badge.
    /// </summary>
    public bool ShowUnscored { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether the badge also shows the Jellyfin community rating ("c8").
    /// </summary>
    public bool ShowImdbScore { get; set; }

    /// <summary>
    /// Gets or sets the badge font size on library cards, in rem units.
    /// </summary>
    public double CardBadgeFontSize { get; set; }

    /// <summary>
    /// Gets or sets the badge font size on detail pages and the video player, in rem units.
    /// </summary>
    public double BadgeFontSize { get; set; }

    /// <summary>
    /// Gets or sets how long score lookups are cached on the server, in minutes (0 disables).
    /// </summary>
    public int CacheMinutes { get; set; }

    /// <summary>
    /// Gets or sets how long subscription entitlement checks are cached, in seconds.
    /// </summary>
    public int EntitlementCacheSeconds { get; set; }

    /// <summary>
    /// Gets or sets the HTTP timeout for API requests, in seconds.
    /// </summary>
    public int RequestTimeoutSeconds { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether diagnostic (verbose) logging is enabled.
    /// Credentials are never logged.
    /// </summary>
    public bool DiagnosticLogging { get; set; }

    /// <summary>
    /// Gets or sets the time of the last successful validation.
    /// </summary>
    public string LastValidatedAt { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the plan name reported by the backend.
    /// </summary>
    public string PlanName { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets a value indicating whether an entitlement was valid at the last check.
    /// </summary>
    public bool Entitled { get; set; }
}
