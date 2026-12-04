namespace Jellyfin.Plugin.WokeJellyfinPro.Services;

/// <summary>
/// Error codes returned by the subscription backend and surfaced to the Jellyfin
/// administrator. They mirror the documented API contract.
/// </summary>
public enum PluginErrorCode
{
    /// <summary>No error.</summary>
    None = 0,

    /// <summary>Not configured yet.</summary>
    NotConfigured,

    /// <summary>Invalid or revoked API key.</summary>
    InvalidApiKey,

    /// <summary>No valid subscription.</summary>
    SubscriptionRequired,

    /// <summary>The paid period has ended.</summary>
    SubscriptionExpired,

    /// <summary>Unknown or reset server installation.</summary>
    ServerNotRegistered,

    /// <summary>The plan's server limit has been reached.</summary>
    ServerActivationLimit,

    /// <summary>Device proof was rejected.</summary>
    ServerAuthenticationFailed,

    /// <summary>Monthly request quota exceeded.</summary>
    ApiQuotaExceeded,

    /// <summary>Rate limited.</summary>
    RateLimited,

    /// <summary>The subscription API is unavailable.</summary>
    ApiUnavailable,

    /// <summary>The account is suspended.</summary>
    AccountSuspended,

    /// <summary>Unexpected failure.</summary>
    Unknown,

    /// <summary>The API key is already bound to another Jellyfin server.</summary>
    ApiKeyAlreadyBound,

    /// <summary>The server id is already registered to another account or key.</summary>
    ServerAlreadyRegistered
}
