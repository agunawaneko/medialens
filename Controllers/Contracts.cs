namespace Jellyfin.Plugin.MediaLens.Controllers;

/// <summary>
/// Score lookup response. The shape matches the existing WokeMeter plugin so the
/// injected client script and scoring UI behave identically.
/// </summary>
public sealed record WokeScoreResponse
{
    /// <summary>Gets a value indicating whether a score was found.</summary>
    public bool Found { get; init; }

    /// <summary>Gets the Jellyfin item id.</summary>
    public string? ItemId { get; init; }

    /// <summary>Gets the provider used for lookup.</summary>
    public string? Provider { get; init; }

    /// <summary>Gets the provider id used for lookup.</summary>
    public string? ProviderId { get; init; }

    /// <summary>Gets the title.</summary>
    public string? Title { get; init; }

    /// <summary>Gets the Wokeometer TL;DR description.</summary>
    public string? Description { get; init; }

    /// <summary>Gets the year.</summary>
    public int? Year { get; init; }

    /// <summary>Gets the Woke Score (0-10).</summary>
    public int? Score { get; init; }

    /// <summary>Gets the IMDb score reported by WokeMeter.</summary>
    public double? ImdbScore { get; init; }

    /// <summary>Gets the rating Jellyfin stores for the item (its community rating).</summary>
    public double? CommunityRating { get; init; }

    /// <summary>Gets the TMDb score.</summary>
    public double? TmdbScore { get; init; }

    /// <summary>Gets the IMDb id.</summary>
    public string? ImdbId { get; init; }

    /// <summary>Gets the TMDb id.</summary>
    public int? TmdbId { get; init; }

    /// <summary>Gets the WokeMeter type.</summary>
    public string? Type { get; init; }

    /// <summary>Gets a link to the WokeMeter web UI.</summary>
    public string? SourceUrl { get; init; }

    /// <summary>Gets a value indicating whether the response came from cache.</summary>
    public bool Cached { get; init; }

    /// <summary>Gets a reason for non-found responses.</summary>
    public string? Reason { get; init; }

    /// <summary>Gets the machine-readable error code, when the lookup failed.</summary>
    public string? Error { get; init; }

    /// <summary>Gets the administrator-facing error message.</summary>
    public string? ErrorMessage { get; init; }
}

/// <summary>Public client configuration returned to the injected script.</summary>
public sealed class MediaLensClientConfig
{
    /// <summary>Gets or sets a value indicating whether badges should render.</summary>
    public bool Enabled { get; set; }

    /// <summary>Gets or sets a value indicating whether the player badge is shown.</summary>
    public bool EnableOnPlayer { get; set; }

    /// <summary>Gets or sets a value indicating whether the details badge is shown.</summary>
    public bool EnableOnItemDetails { get; set; }

    /// <summary>Gets or sets a value indicating whether the Wokeometer description is shown above the overview.</summary>
    public bool EnableWokeDescription { get; set; }

    /// <summary>Gets or sets a value indicating whether grid badges are shown.</summary>
    public bool EnableOnGrid { get; set; }

    /// <summary>Gets or sets a value indicating whether badges are burned into poster images.
    /// The browser script then skips its own card badge, so the badge is not drawn twice.</summary>
    public bool PosterOverlay { get; set; }

    /// <summary>Gets or sets a value indicating whether unscored titles show a badge.</summary>
    public bool ShowUnscored { get; set; }

    /// <summary>Gets or sets a value indicating whether the badge also shows the Jellyfin community rating.</summary>
    public bool ShowImdbScore { get; set; }

    /// <summary>Gets or sets the grid badge font size in rem.</summary>
    public double CardBadgeFontSize { get; set; }

    /// <summary>Gets or sets the detail page and player badge font size in rem.</summary>
    public double BadgeFontSize { get; set; }

    /// <summary>Gets or sets the connection status for diagnostics.</summary>
    public string ConnectionStatus { get; set; } = "unconfigured";
}

/// <summary>Administrator activation request.</summary>
public sealed class ActivatePluginRequest
{
    /// <summary>Gets or sets an API key to store before activating.</summary>
    public string? ApiKey { get; set; }

    /// <summary>Gets or sets a server display name.</summary>
    public string? ServerName { get; set; }

    /// <summary>Gets or sets a score API base URL override.</summary>
    public string? ScoreApiBaseUrl { get; set; }

    /// <summary>Gets or sets a subscription API base URL override.</summary>
    public string? SubscriptionApiBaseUrl { get; set; }
}

/// <summary>Device secret rotation payload.</summary>
public sealed class DeviceSecretRequest
{
    /// <summary>Gets or sets the new device secret.</summary>
    public string? DeviceSecret { get; set; }
}
