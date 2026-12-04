using System.Collections.Generic;

namespace Jellyfin.Plugin.WokeJellyfinPro.Services;

/// <summary>
/// Entitlement snapshot cached briefly by the plugin. The backend stays
/// authoritative, so this is never used to grant access without periodic checks.
/// </summary>
public sealed class SubscriptionSnapshot
{
    /// <summary>Gets or sets a value indicating whether the subscription is entitled.</summary>
    public bool Entitled { get; set; }

    /// <summary>Gets or sets the subscription status (ACTIVE, CANCELING, EXPIRED, FREE...).</summary>
    public string Status { get; set; } = "UNKNOWN";

    /// <summary>Gets or sets the plan code.</summary>
    public string PlanCode { get; set; } = string.Empty;

    /// <summary>Gets or sets the plan display name.</summary>
    public string PlanName { get; set; } = string.Empty;

    /// <summary>Gets or sets the optional period end (ISO 8601).</summary>
    public string? CurrentPeriodEnd { get; set; }

    /// <summary>Gets or sets the monthly quota. Null means fair use.</summary>
    public int? Quota { get; set; }

    /// <summary>Gets or sets requests used in the current period.</summary>
    public int Used { get; set; }

    /// <summary>Gets or sets requests remaining, when the plan has a quota.</summary>
    public int? Remaining { get; set; }
}

/// <summary>Result of an activation attempt.</summary>
public sealed class ActivationResult
{
    /// <summary>Gets or sets a value indicating whether activation succeeded.</summary>
    public bool Success { get; set; }

    /// <summary>Gets or sets the failure code.</summary>
    public PluginErrorCode Error { get; set; }

    /// <summary>Gets or sets the administrator-facing message.</summary>
    public string Message { get; set; } = string.Empty;

    /// <summary>Gets or sets the registered server id.</summary>
    public string ServerId { get; set; } = string.Empty;

    /// <summary>Gets or sets the entitlement snapshot after activation.</summary>
    public SubscriptionSnapshot? Subscription { get; set; }
}

/// <summary>A failed entitlement or score request.</summary>
public sealed class PluginFailure
{
    /// <summary>Gets or sets the error code.</summary>
    public PluginErrorCode Code { get; set; }

    /// <summary>Gets or sets the HTTP status.</summary>
    public int StatusCode { get; set; }

    /// <summary>Gets or sets the administrator-facing message.</summary>
    public string Message { get; set; } = string.Empty;
}

/// <summary>Shape of the subscription object returned by the backend.</summary>
public sealed class SubscriptionPayload
{
    /// <summary>Gets or sets a value indicating whether the account is entitled.</summary>
    public bool Entitled { get; set; }

    /// <summary>Gets or sets the status.</summary>
    public string Status { get; set; } = string.Empty;

    /// <summary>Gets or sets the plan code.</summary>
    public string Plan { get; set; } = string.Empty;

    /// <summary>Gets or sets the plan name.</summary>
    public string PlanName { get; set; } = string.Empty;

    /// <summary>Gets or sets the period end.</summary>
    public string? CurrentPeriodEnd { get; set; }

    /// <summary>Gets or sets the quota.</summary>
    public int? Quota { get; set; }

    /// <summary>Gets or sets used requests.</summary>
    public int Used { get; set; }

    /// <summary>Gets or sets remaining requests.</summary>
    public int? Remaining { get; set; }
}

/// <summary>JSON body sent when registering an installation.</summary>
public sealed class ActivationRequest
{
    /// <summary>Gets or sets the server id.</summary>
    public string ServerId { get; set; } = string.Empty;

    /// <summary>Gets or sets the server display name.</summary>
    public string ServerName { get; set; } = string.Empty;

    /// <summary>Gets or sets the device secret.</summary>
    public string DeviceSecret { get; set; } = string.Empty;

    /// <summary>Gets or sets the subscription API key.</summary>
    public string ApiKey { get; set; } = string.Empty;
}

/// <summary>Activation response envelope.</summary>
public sealed class ActivationResponse
{
    /// <summary>Gets or sets a value indicating whether activation succeeded.</summary>
    public bool Activated { get; set; }

    /// <summary>Gets or sets the server details.</summary>
    public ActivationServer? Server { get; set; }

    /// <summary>Gets or sets the subscription snapshot.</summary>
    public SubscriptionPayload? Subscription { get; set; }

    /// <summary>Gets or sets the heartbeat interval suggested by the backend.</summary>
    public int HeartbeatIntervalSeconds { get; set; } = 300;

    /// <summary>Gets or sets the entitlement cache TTL suggested by the backend.</summary>
    public int EntitlementTtlSeconds { get; set; } = 300;
}

/// <summary>Server identity in an activation response.</summary>
public sealed class ActivationServer
{
    /// <summary>Gets or sets the internal id.</summary>
    public string? Id { get; set; }

    /// <summary>Gets or sets the server id.</summary>
    public string ServerId { get; set; } = string.Empty;

    /// <summary>Gets or sets the display name.</summary>
    public string ServerName { get; set; } = string.Empty;

    /// <summary>Gets or sets the activation status.</summary>
    public string Status { get; set; } = string.Empty;
}

/// <summary>Validation response envelope.</summary>
public sealed class ValidationResponse
{
    /// <summary>Gets or sets a value indicating whether the entitlement is valid.</summary>
    public bool Valid { get; set; }

    /// <summary>Gets or sets the subscription snapshot.</summary>
    public SubscriptionPayload? Subscription { get; set; }

    /// <summary>Gets or sets the entitlement cache TTL.</summary>
    public int EntitlementTtlSeconds { get; set; } = 300;

    /// <summary>Gets or sets the heartbeat interval.</summary>
    public int HeartbeatIntervalSeconds { get; set; } = 300;
}

/// <summary>Error envelope returned by the backend.</summary>
public sealed class ApiErrorPayload
{
    /// <summary>Gets or sets the machine-readable error code.</summary>
    public string? Error { get; set; }

    /// <summary>Gets or sets the human-readable message.</summary>
    public string? Message { get; set; }
}
