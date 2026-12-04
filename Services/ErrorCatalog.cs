using System;

namespace Jellyfin.Plugin.WokeJellyfinPro.Services;

/// <summary>
/// Shared, side-effect free mapping of backend error codes to plugin error codes
/// and administrator-facing messages.
/// </summary>
public static class ErrorCatalog
{
    /// <summary>
    /// Maps a backend `error` string to a plugin error code.
    /// </summary>
    /// <param name="apiCode">Backend error code.</param>
    /// <returns>The matching code, or Unknown.</returns>
    public static PluginErrorCode FromApiCode(string? apiCode)
    {
        return (apiCode ?? string.Empty).Trim().ToUpperInvariant() switch
        {
            "INVALID_API_KEY" => PluginErrorCode.InvalidApiKey,
            "ACCOUNT_SUSPENDED" => PluginErrorCode.AccountSuspended,
            "SUBSCRIPTION_REQUIRED" => PluginErrorCode.SubscriptionRequired,
            "SUBSCRIPTION_EXPIRED" => PluginErrorCode.SubscriptionExpired,
            "SERVER_NOT_REGISTERED" => PluginErrorCode.ServerNotRegistered,
            "SERVER_ACTIVATION_LIMIT" => PluginErrorCode.ServerActivationLimit,
            "SERVER_AUTHENTICATION_FAILED" => PluginErrorCode.ServerAuthenticationFailed,
            "API_KEY_ALREADY_BOUND" => PluginErrorCode.ApiKeyAlreadyBound,
            "SERVER_ALREADY_REGISTERED" => PluginErrorCode.ServerAlreadyRegistered,
            "API_QUOTA_EXCEEDED" => PluginErrorCode.ApiQuotaExceeded,
            "RATE_LIMITED" => PluginErrorCode.RateLimited,
            "API_UNAVAILABLE" => PluginErrorCode.ApiUnavailable,
            _ => PluginErrorCode.Unknown
        };
    }

    /// <summary>
    /// Maps an HTTP status to a fallback plugin error code.
    /// </summary>
    /// <param name="statusCode">HTTP status.</param>
    /// <returns>The matching code.</returns>
    public static PluginErrorCode FromHttpStatus(int statusCode)
    {
        return statusCode switch
        {
            401 => PluginErrorCode.InvalidApiKey,
            403 => PluginErrorCode.SubscriptionRequired,
            429 => PluginErrorCode.RateLimited,
            408 or 425 or >= 500 => PluginErrorCode.ApiUnavailable,
            _ => PluginErrorCode.Unknown
        };
    }

    /// <summary>
    /// Returns whether a status should be retried with backoff.
    /// </summary>
    /// <param name="statusCode">HTTP status.</param>
    /// <returns>True for transient failures.</returns>
    public static bool IsTransientStatus(int statusCode)
    {
        return statusCode is 408 or 425 or 429 or 500 or 502 or 503 or 504;
    }

    /// <summary>
    /// Actionable message shown to the Jellyfin administrator.
    /// </summary>
    /// <param name="code">Error code.</param>
    /// <returns>Message text.</returns>
    public static string Describe(PluginErrorCode code)
    {
        return code switch
        {
            PluginErrorCode.None => string.Empty,
            PluginErrorCode.NotConfigured => "Configure a subscription API key in the plugin settings.",
            PluginErrorCode.InvalidApiKey => "The API key is invalid or was revoked. Create a new key in the dashboard and save it here.",
            PluginErrorCode.SubscriptionRequired => "An active WokeJellyfinPro subscription is required. Choose a paid plan in the dashboard.",
            PluginErrorCode.SubscriptionExpired => "The subscription has expired. Renew the plan to restore Woke Scores.",
            PluginErrorCode.ServerNotRegistered => "This Jellyfin server is not registered. Activate it from the plugin settings.",
            PluginErrorCode.ServerActivationLimit => "The plan's Jellyfin server limit has been reached. Reset an old server or upgrade the plan.",
            PluginErrorCode.ServerAuthenticationFailed => "Device authentication failed. Reset this server in the dashboard and activate it again.",
            PluginErrorCode.ApiQuotaExceeded => "The monthly API request quota has been exceeded. Upgrade the plan or wait for the next period.",
            PluginErrorCode.RateLimited => "The subscription API is rate limiting requests. Scores resume automatically.",
            PluginErrorCode.ApiUnavailable => "The subscription API is temporarily unavailable. Jellyfin keeps working; scores return when it recovers.",
            PluginErrorCode.AccountSuspended => "The account is suspended. Contact the operator of the WokeJellyfinPro service.",
            PluginErrorCode.ApiKeyAlreadyBound => "This API key is already bound to another Jellyfin server. Create a separate key for each server in the dashboard and paste the new key here.",
            PluginErrorCode.ServerAlreadyRegistered => "This Jellyfin server is already registered to another account or API key. Reset it in the dashboard, then activate it again.",
            _ => "The WokeJellyfinPro service returned an unexpected response."
        };
    }
}
