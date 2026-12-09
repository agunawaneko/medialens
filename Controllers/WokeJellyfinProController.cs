using System;
using System.Globalization;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using Jellyfin.Plugin.MediaLens.Services;
using MediaBrowser.Controller.Library;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;

namespace Jellyfin.Plugin.MediaLens.Controllers;

/// <summary>
/// Serves the injected browser script, score lookups and administrator setup
/// endpoints. The API key and device secret never reach the browser.
/// </summary>
[ApiController]
[Route("MediaLens")]
public class MediaLensController : ControllerBase
{
    private readonly ILibraryManager _libraryManager;
    private readonly IWokeScoreService _scoreService;
    private readonly ISubscriptionService _subscriptionService;
    private readonly IInstallationIdentityService _identityService;
    private readonly ILogger<MediaLensController> _logger;

    /// <summary>
    /// Initializes a new instance of the <see cref="MediaLensController"/> class.
    /// </summary>
    /// <param name="libraryManager">Library manager.</param>
    /// <param name="scoreService">Score service.</param>
    /// <param name="subscriptionService">Subscription service.</param>
    /// <param name="identityService">Installation identity service.</param>
    /// <param name="logger">Logger.</param>
    public MediaLensController(
        ILibraryManager libraryManager,
        IWokeScoreService scoreService,
        ISubscriptionService subscriptionService,
        IInstallationIdentityService identityService,
        ILogger<MediaLensController> logger)
    {
        _libraryManager = libraryManager;
        _scoreService = scoreService;
        _subscriptionService = subscriptionService;
        _identityService = identityService;
        _logger = logger;
    }

    private static PluginConfiguration? Config => Plugin.Instance?.Configuration;

    /// <summary>
    /// Gets the injected client script.
    /// </summary>
    /// <returns>JavaScript file.</returns>
    [HttpGet("ClientScript")]
    [AllowAnonymous]
    [Produces("application/javascript")]
    public ActionResult GetClientScript()
    {
        var assembly = Assembly.GetExecutingAssembly();
        var resourceName = string.Format(
            CultureInfo.InvariantCulture,
            "{0}.Web.medialens.js",
            GetType().Namespace?.Replace(".Controllers", string.Empty, StringComparison.Ordinal));
        var stream = assembly.GetManifestResourceStream(resourceName);
        if (stream is null)
        {
            foreach (var name in assembly.GetManifestResourceNames())
            {
                if (name.EndsWith("medialens.js", StringComparison.OrdinalIgnoreCase))
                {
                    stream = assembly.GetManifestResourceStream(name);
                    break;
                }
            }
        }

        return stream is null ? NotFound() : File(stream, "application/javascript; charset=utf-8");
    }

    /// <summary>
    /// Gets public client configuration for the injected script.
    /// </summary>
    /// <returns>Public client settings.</returns>
    [HttpGet("ClientConfig")]
    [Authorize]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public ActionResult<MediaLensClientConfig> GetClientConfig()
    {
        var config = Config;
        var configured = config is not null
            && !string.IsNullOrWhiteSpace(config.SubscriptionApiKey);

        var requestCount = System.Threading.Interlocked.Increment(ref onlineCounter);
        if (requestCount % 60 == 0 && configured)
        {
            _ = _subscriptionService.HeartbeatAsync(CancellationToken.None);
        }

        return Ok(new MediaLensClientConfig
        {
            Enabled = configured && config!.Entitled,
            EnableOnPlayer = false,
            EnableOnItemDetails = false,
            EnableOnGrid = config?.EnableOnGrid ?? true,
            PosterOverlay = config?.EnablePosterOverlay == true && (config.OverlayPrimary || config.OverlayThumb),
            EnableWokeDescription = config?.EnableWokeDescription ?? false,
            ShowUnscored = config?.ShowUnscored ?? false,
            ShowImdbScore = config?.ShowImdbScore ?? false,
            CardBadgeFontSize = config?.CardBadgeFontSize > 0 ? config.CardBadgeFontSize : 1,
            BadgeFontSize = config?.BadgeFontSize > 0 ? config.BadgeFontSize : 0.9,
            ConnectionStatus = config?.ConnectionStatus ?? "unconfigured"
        });
    }

    /// <summary>
    /// Resolves the Woke Score for a Jellyfin item.
    /// </summary>
    /// <param name="itemId">Jellyfin item id.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Score payload.</returns>
    [HttpGet("Score/{itemId}")]
    [Authorize]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status503ServiceUnavailable)]
    public async Task<ActionResult<WokeScoreResponse>> GetScore([FromRoute] string itemId, CancellationToken cancellationToken)
    {
        if (!Guid.TryParse(itemId, out var jellyfinItemId))
        {
            return BadRequest(new { error = "INVALID_ITEM_ID" });
        }

        var config = Config;
        if (config is null || string.IsNullOrWhiteSpace(config.SubscriptionApiKey))
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable, new
            {
                error = "NOT_CONFIGURED",
                message = ErrorCatalog.Describe(PluginErrorCode.NotConfigured)
            });
        }

        var item = _libraryManager.GetItemById(jellyfinItemId);
        if (item is null)
        {
            return NotFound(new { error = "ITEM_NOT_FOUND" });
        }

        var response = await _scoreService.GetScoreAsync(item, cancellationToken).ConfigureAwait(false);
        if (response is null)
        {
            return StatusCode(StatusCodes.Status502BadGateway, new { error = "API_UNAVAILABLE" });
        }

        return Ok(response);
    }

    /// <summary>
    /// Connection status for the administrator configuration page. Contains no
    /// credentials; the device secret is never returned.
    /// </summary>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Sanitized status.</returns>
    [HttpGet("Status")]
    [Authorize(Policy = "RequiresElevation")]
    public async Task<ActionResult> GetStatus(CancellationToken cancellationToken)
    {
        var config = Config;
        var identity = await _identityService.GetOrCreateAsync(cancellationToken).ConfigureAwait(false);
        var snapshot = config is not null && !string.IsNullOrWhiteSpace(config.SubscriptionApiKey)
            ? await _subscriptionService.GetEntitlementAsync(false, cancellationToken).ConfigureAwait(false)
            : null;

        return Ok(new
        {
            configured = config is not null
                && !string.IsNullOrWhiteSpace(config.SubscriptionApiKey),
            serverId = identity.ServerId,
            connectionStatus = config?.ConnectionStatus ?? "unconfigured",
            entitled = snapshot?.Entitled ?? config?.Entitled ?? false,
            status = snapshot?.Status ?? "UNKNOWN",
            planName = snapshot?.PlanName ?? config?.PlanName ?? string.Empty,
            currentPeriodEnd = snapshot?.CurrentPeriodEnd,
            quota = snapshot?.Quota,
            used = snapshot?.Used,
            remaining = snapshot?.Remaining,
            lastValidatedAt = config?.LastValidatedAt ?? string.Empty,
            lastError = config?.LastError ?? string.Empty
        });
    }

    /// <summary>
    /// Registers this installation with the subscription backend.
    /// </summary>
    /// <param name="request">Optional API key override and server name.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Activation result.</returns>
    [HttpPost("Activate")]
    [Authorize(Policy = "RequiresElevation")]
    public async Task<ActionResult> Activate([FromBody] ActivatePluginRequest? request, CancellationToken cancellationToken)
    {
        var config = Config;
        if (config is null)
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable, new { error = "NOT_CONFIGURED" });
        }

        if (!string.IsNullOrWhiteSpace(request?.ApiKey))
        {
            var key = request!.ApiKey!.Trim();
            if (key.Length < 8)
            {
                return BadRequest(new { error = "INVALID_API_KEY", message = "The API key is too short." });
            }

            config.SubscriptionApiKey = key;
            _subscriptionService.InvalidateCache();
        }

        Plugin.Instance?.UpdateConfiguration(config);
        var serverName = string.IsNullOrWhiteSpace(request?.ServerName)
            ? Environment.MachineName
            : request!.ServerName!.Trim();

        var result = await _subscriptionService.ActivateAsync(serverName, cancellationToken).ConfigureAwait(false);
        _logger.LogInformation(
            "MediaLens activation {Outcome} for {ServerId}",
            result.Success ? "succeeded" : "failed",
            result.ServerId);

        return Ok(new
        {
            success = result.Success,
            activated = result.Success,
            error = result.Success ? null : result.Error.ToString().ToUpperInvariant(),
            message = result.Message,
            serverId = result.ServerId,
            subscription = result.Subscription
        });
    }

    /// <summary>
    /// Validates the current entitlement immediately.
    /// </summary>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Validation result.</returns>
    [HttpPost("Validate")]
    [Authorize(Policy = "RequiresElevation")]
    public async Task<ActionResult> Validate(CancellationToken cancellationToken)
    {
        try
        {
            var failure = await _subscriptionService.ValidateAsync(cancellationToken).ConfigureAwait(false);
            return Ok(new
            {
                valid = failure is null,
                error = failure is null ? null : failure.Code.ToString().ToUpperInvariant(),
                message = failure is null ? null : failure.Message,
                connectionStatus = Config?.ConnectionStatus ?? "unknown",
                planName = Config?.PlanName ?? string.Empty,
                lastValidatedAt = Config?.LastValidatedAt ?? string.Empty
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "MediaLens validation failed");
            return StatusCode(StatusCodes.Status503ServiceUnavailable, new
            {
                valid = false,
                error = "API_UNAVAILABLE",
                message = "The subscription API is temporarily unavailable.",
                connectionStatus = Config?.ConnectionStatus ?? "unknown",
                planName = Config?.PlanName ?? string.Empty,
                lastValidatedAt = Config?.LastValidatedAt ?? string.Empty
            });
        }
    }

    /// <summary>
    /// Sends a heartbeat and reports the current entitlement.
    /// </summary>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Heartbeat result.</returns>
    [HttpPost("Heartbeat")]
    [Authorize(Policy = "RequiresElevation")]
    public async Task<ActionResult> Heartbeat(CancellationToken cancellationToken)
    {
        var snapshot = await _subscriptionService.HeartbeatAsync(cancellationToken).ConfigureAwait(false);
        return Ok(new
        {
            ok = snapshot is not null,
            entitled = snapshot?.Entitled ?? false,
            status = snapshot?.Status ?? "UNKNOWN",
            message = snapshot is null ? ErrorCatalog.Describe(PluginErrorCode.ApiUnavailable) : null
        });
    }

    /// <summary>
    /// Stores a device secret rotated from the dashboard.
    /// </summary>
    /// <param name="request">The new secret.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Confirmation.</returns>
    [HttpPost("DeviceSecret")]
    [Authorize(Policy = "RequiresElevation")]
    public async Task<ActionResult> StoreDeviceSecret([FromBody] DeviceSecretRequest? request, CancellationToken cancellationToken)
    {
        if (request is null || string.IsNullOrWhiteSpace(request.DeviceSecret) || request.DeviceSecret!.Trim().Length < 32)
        {
            return BadRequest(new { error = "INVALID_SECRET", message = "A device secret of at least 32 characters is required." });
        }

        var identity = await _identityService.StoreRotatedSecretAsync(request.DeviceSecret!.Trim(), cancellationToken)
            .ConfigureAwait(false);
        _subscriptionService.InvalidateCache();
        return Ok(new { ok = true, serverId = identity.ServerId });
    }

    private static int onlineCounter;
}
