using System.Threading;
using System.Threading.Tasks;

namespace Jellyfin.Plugin.WokeJellyfinPro.Services;

/// <summary>
/// Talks to the WokeJellyfinPro subscription backend.
/// </summary>
public interface ISubscriptionService
{
    /// <summary>
    /// Registers this installation with the backend using the configured API key.
    /// </summary>
    /// <param name="serverName">Display name for the server.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The activation result.</returns>
    Task<ActivationResult> ActivateAsync(string serverName, CancellationToken cancellationToken);

    /// <summary>
    /// Returns a cached or freshly validated entitlement snapshot.
    /// </summary>
    /// <param name="forceRefresh">Bypass the cache.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The snapshot, or null when validation failed.</returns>
    Task<SubscriptionSnapshot?> GetEntitlementAsync(bool forceRefresh, CancellationToken cancellationToken);

    /// <summary>
    /// Sends a heartbeat and returns the current entitlement.
    /// </summary>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The snapshot, or null when authentication failed.</returns>
    Task<SubscriptionSnapshot?> HeartbeatAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Validates the entitlement immediately, translating failures into codes.
    /// </summary>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The failure, or null when valid.</returns>
    Task<PluginFailure?> ValidateAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Clears cached entitlement state (for example after the API key changes).
    /// </summary>
    void InvalidateCache();

    /// <summary>
    /// Maps an error code to an actionable administrator message.
    /// </summary>
    /// <param name="code">Error code.</param>
    /// <returns>Message text.</returns>
    string Describe(PluginErrorCode code);
}
