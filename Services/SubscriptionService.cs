using System;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;

namespace Jellyfin.Plugin.WokeJellyfinPro.Services;

/// <summary>
/// Subscription backend client with short-lived entitlement caching, exponential
/// backoff with jitter for transient failures, and no retries for permanent
/// authorization errors. Credentials are never written to logs.
/// </summary>
public sealed class SubscriptionService : ISubscriptionService
{
    private const int MaxAttempts = RetryPolicy.MaxAttempts;
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true
    };

    private readonly IHttpClientFactory _httpClientFactory;
    private readonly IInstallationIdentityService _identityService;
    private readonly ILogger<SubscriptionService> _logger;
    private readonly SemaphoreSlim _refreshGate = new(1, 1);

    private SubscriptionSnapshot? _cachedSnapshot;
    private DateTimeOffset _cachedUntil = DateTimeOffset.MinValue;
    private string _cachedKey = string.Empty;
    private PluginFailure? _lastFailure;

    /// <summary>
    /// Initializes a new instance of the <see cref="SubscriptionService"/> class.
    /// </summary>
    /// <param name="httpClientFactory">HTTP client factory.</param>
    /// <param name="identityService">Installation identity service.</param>
    /// <param name="logger">Logger.</param>
    public SubscriptionService(
        IHttpClientFactory httpClientFactory,
        IInstallationIdentityService identityService,
        ILogger<SubscriptionService> logger)
    {
        _httpClientFactory = httpClientFactory;
        _identityService = identityService;
        _logger = logger;
    }

    private static PluginConfiguration? Config => Plugin.Instance?.Configuration;

    /// <inheritdoc />
    public void InvalidateCache()
    {
        _cachedSnapshot = null;
        _cachedUntil = DateTimeOffset.MinValue;
        _cachedKey = string.Empty;
        _lastFailure = null;
    }

    /// <inheritdoc />
    public string Describe(PluginErrorCode code) => ErrorCatalog.Describe(code);

    /// <inheritdoc />
    public async Task<ActivationResult> ActivateAsync(string serverName, CancellationToken cancellationToken)
    {
        var config = Config;
        if (config is null)
        {
            return Failure(PluginErrorCode.NotConfigured);
        }

        var apiKey = (config.SubscriptionApiKey ?? string.Empty).Trim();
        var baseUrl = SubscriptionBaseUrl(config);
        if (apiKey.Length == 0 || baseUrl.Length == 0)
        {
            UpdateState("unconfigured", Describe(PluginErrorCode.NotConfigured), null, null);
            return Failure(PluginErrorCode.NotConfigured);
        }

        var identity = await _identityService.GetOrCreateAsync(cancellationToken).ConfigureAwait(false);
        var name = string.IsNullOrWhiteSpace(serverName) ? "Jellyfin" : serverName.Trim();
        var payload = new ActivationRequest
        {
            ServerId = identity.ServerId,
            ServerName = name,
            DeviceSecret = identity.DeviceSecret,
            ApiKey = apiKey
        };

        var json = JsonSerializer.Serialize(payload, JsonOptions);
        var result = await SendWithRetryAsync(
            () =>
            {
                var request = new HttpRequestMessage(HttpMethod.Post, $"{baseUrl}/api/plugin/activate");
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);
                request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
                request.Content = new StringContent(json, Encoding.UTF8, "application/json");
                return request;
            },
            cancellationToken).ConfigureAwait(false);

        if (result.Failure is not null)
        {
            UpdateState(StatusFor(result.Failure.Code), result.Failure.Message, false, null);
            return new ActivationResult { Success = false, Error = result.Failure.Code, Message = result.Failure.Message, ServerId = identity.ServerId };
        }

        var response = TryDeserialize<ActivationResponse>(result.Body);
        if (response is null || !response.Activated)
        {
            var code = CodeFromBody(result.Body) ?? PluginErrorCode.Unknown;
            var message = MessageFromBody(result.Body) ?? Describe(code);
            UpdateState(StatusFor(code), message, false, null);
            return new ActivationResult { Success = false, Error = code, Message = message, ServerId = identity.ServerId };
        }

        var snapshot = ToSnapshot(response.Subscription);
        _cachedSnapshot = snapshot;
        _cachedKey = apiKey;
        _cachedUntil = DateTimeOffset.UtcNow.AddSeconds(TtlSeconds(response.EntitlementTtlSeconds));
        _lastFailure = null;

        if (!string.IsNullOrWhiteSpace(response.Server?.ServerId))
        {
            config.ServerId = response.Server!.ServerId;
        }

        UpdateState(snapshot.Entitled ? "active" : "subscription_inactive", string.Empty, snapshot.Entitled, snapshot.PlanName);
        _logger.LogInformation(
            "WokeJellyfinPro activated server {ServerId} on plan {Plan} (entitled: {Entitled})",
            config.ServerId,
            snapshot.PlanName,
            snapshot.Entitled);

        return new ActivationResult
        {
            Success = true,
            ServerId = config.ServerId,
            Message = snapshot.Entitled
                ? $"Activated on the {snapshot.PlanName} plan."
                : "Server registered, but the subscription is not active.",
            Subscription = snapshot
        };
    }

    /// <inheritdoc />
    public async Task<SubscriptionSnapshot?> GetEntitlementAsync(bool forceRefresh, CancellationToken cancellationToken)
    {
        var config = Config;
        if (config is null)
        {
            return null;
        }

        var apiKey = (config.SubscriptionApiKey ?? string.Empty).Trim();
        if (apiKey.Length == 0 || SubscriptionBaseUrl(config).Length == 0)
        {
            UpdateState("unconfigured", Describe(PluginErrorCode.NotConfigured), false, null);
            return null;
        }

        if (!forceRefresh
            && _cachedSnapshot is not null
            && string.Equals(_cachedKey, apiKey, StringComparison.Ordinal)
            && _cachedUntil > DateTimeOffset.UtcNow)
        {
            return _cachedSnapshot;
        }

        await _refreshGate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (!forceRefresh
                && _cachedSnapshot is not null
                && string.Equals(_cachedKey, apiKey, StringComparison.Ordinal)
                && _cachedUntil > DateTimeOffset.UtcNow)
            {
                return _cachedSnapshot;
            }

            return await RefreshAsync(apiKey, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _refreshGate.Release();
        }
    }

    /// <inheritdoc />
    public async Task<PluginFailure?> ValidateAsync(CancellationToken cancellationToken)
    {
        var config = Config;
        var apiKey = (config?.SubscriptionApiKey ?? string.Empty).Trim();
        if (config is null || apiKey.Length == 0)
        {
            return new PluginFailure
            {
                Code = PluginErrorCode.NotConfigured,
                StatusCode = 0,
                Message = Describe(PluginErrorCode.NotConfigured)
            };
        }

        _cachedUntil = DateTimeOffset.MinValue;
        var snapshot = await GetEntitlementAsync(true, cancellationToken).ConfigureAwait(false);
        if (snapshot is null)
        {
            return _lastFailure ?? new PluginFailure
            {
                Code = PluginErrorCode.Unknown,
                StatusCode = 0,
                Message = Describe(PluginErrorCode.Unknown)
            };
        }

        return snapshot.Entitled
            ? null
            : new PluginFailure
            {
                Code = snapshot.Status == "EXPIRED" ? PluginErrorCode.SubscriptionExpired : PluginErrorCode.SubscriptionRequired,
                StatusCode = 403,
                Message = Describe(snapshot.Status == "EXPIRED" ? PluginErrorCode.SubscriptionExpired : PluginErrorCode.SubscriptionRequired)
            };
    }

    /// <inheritdoc />
    public async Task<SubscriptionSnapshot?> HeartbeatAsync(CancellationToken cancellationToken)
    {
        var config = Config;
        var apiKey = (config?.SubscriptionApiKey ?? string.Empty).Trim();
        var baseUrl = config is null ? string.Empty : SubscriptionBaseUrl(config);
        if (config is null || apiKey.Length == 0 || baseUrl.Length == 0)
        {
            return null;
        }

        var identity = await _identityService.GetOrCreateAsync(cancellationToken).ConfigureAwait(false);
        var result = await SendWithRetryAsync(
            () => DeviceRequest(HttpMethod.Post, $"{baseUrl}/api/plugin/heartbeat", apiKey, identity),
            cancellationToken).ConfigureAwait(false);

        if (result.Failure is not null)
        {
            UpdateState(StatusFor(result.Failure.Code), result.Failure.Message, false, null);
            _lastFailure = result.Failure;
            return null;
        }

        var response = TryDeserialize<ValidationResponse>(result.Body);
        var snapshot = ToSnapshot(response?.Subscription);
        _cachedSnapshot = snapshot;
        _cachedKey = apiKey;
        _cachedUntil = DateTimeOffset.UtcNow.AddSeconds(TtlSeconds(response?.EntitlementTtlSeconds ?? 300));
        _lastFailure = null;
        UpdateState(snapshot.Entitled ? "active" : "subscription_inactive", string.Empty, snapshot.Entitled, snapshot.PlanName);
        return snapshot;
    }

    private async Task<SubscriptionSnapshot?> RefreshAsync(string apiKey, CancellationToken cancellationToken)
    {
        var config = Config;
        if (config is null)
        {
            return null;
        }

        var baseUrl = SubscriptionBaseUrl(config);
        var identity = await _identityService.GetOrCreateAsync(cancellationToken).ConfigureAwait(false);
        var result = await SendWithRetryAsync(
            () => DeviceRequest(HttpMethod.Post, $"{baseUrl}/api/plugin/validate", apiKey, identity),
            cancellationToken).ConfigureAwait(false);

        if (result.Failure is not null)
        {
            _lastFailure = result.Failure;
            _cachedSnapshot = null;
            _cachedUntil = DateTimeOffset.UtcNow.AddSeconds(30);
            UpdateState(StatusFor(result.Failure.Code), result.Failure.Message, false, null);
            return null;
        }

        var response = TryDeserialize<ValidationResponse>(result.Body);
        if (response?.Subscription is null)
        {
            _lastFailure = new PluginFailure
            {
                Code = PluginErrorCode.Unknown,
                StatusCode = result.StatusCode,
                Message = Describe(PluginErrorCode.Unknown)
            };
            _cachedUntil = DateTimeOffset.UtcNow.AddSeconds(30);
            UpdateState("error", _lastFailure.Message, false, null);
            return null;
        }

        var snapshot = ToSnapshot(response.Subscription);
        _cachedSnapshot = snapshot;
        _cachedKey = apiKey;
        _cachedUntil = DateTimeOffset.UtcNow.AddSeconds(TtlSeconds(response.EntitlementTtlSeconds));
        _lastFailure = null;

        UpdateState(
            snapshot.Entitled ? "active" : "subscription_inactive",
            snapshot.Entitled ? string.Empty : Describe(PluginErrorCode.SubscriptionRequired),
            snapshot.Entitled,
            snapshot.PlanName);
        return snapshot;
    }

    private static HttpRequestMessage DeviceRequest(HttpMethod method, string url, string apiKey, InstallationIdentity identity)
    {
        var request = new HttpRequestMessage(method, url);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        request.Headers.TryAddWithoutValidation("X-Jellyfin-Server-ID", identity.ServerId);
        request.Headers.TryAddWithoutValidation("X-Jellyfin-Device-Proof", identity.DeviceSecret);
        request.Content = new StringContent("{}", Encoding.UTF8, "application/json");
        return request;
    }

    private async Task<HttpResult> SendWithRetryAsync(Func<HttpRequestMessage> requestFactory, CancellationToken cancellationToken)
    {
        var client = _httpClientFactory.CreateClient(ServiceRegistrator.HttpClientName);
        for (var attempt = 1; attempt <= MaxAttempts; attempt++)
        {
            try
            {
                using var request = requestFactory();
                using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                timeoutCts.CancelAfter(TimeSpan.FromSeconds(Math.Clamp(Config?.RequestTimeoutSeconds ?? 10, 1, 60)));

                using var response = await client.SendAsync(request, HttpCompletionOption.ResponseContentRead, timeoutCts.Token)
                    .ConfigureAwait(false);
                var body = await response.Content.ReadAsStringAsync(timeoutCts.Token).ConfigureAwait(false);

                if (IsSuccess(response.StatusCode))
                {
                    return new HttpResult((int)response.StatusCode, body, null);
                }

                var code = ErrorFromStatus(response.StatusCode, body);
                if (!IsTransient(response.StatusCode) || attempt == MaxAttempts)
                {
                    return new HttpResult((int)response.StatusCode, body, new PluginFailure
                    {
                        Code = code,
                        StatusCode = (int)response.StatusCode,

                        // The backend message names the exact fix (for example
                        // "create a separate key for each server"); the catalog
                        // text is only the fallback.
                        Message = MessageFromBody(body) ?? Describe(code)
                    });
                }

                _logger.LogDebug("WokeJellyfinPro request returned {StatusCode}; retrying", (int)response.StatusCode);
                await DelayAsync(attempt, response.Headers.RetryAfter?.Delta, cancellationToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                if (attempt == MaxAttempts)
                {
                    return Unavailable();
                }

                await DelayAsync(attempt, null, cancellationToken).ConfigureAwait(false);
            }
            catch (HttpRequestException ex)
            {
                _logger.LogWarning("WokeJellyfinPro API request failed: {Message}", ex.Message);
                if (attempt == MaxAttempts)
                {
                    return Unavailable();
                }

                await DelayAsync(attempt, null, cancellationToken).ConfigureAwait(false);
            }
        }

        return Unavailable();
    }

    private static async Task DelayAsync(int attempt, TimeSpan? retryAfter, CancellationToken cancellationToken)
    {
        await Task.Delay(RetryPolicy.NextDelay(attempt, retryAfter), cancellationToken).ConfigureAwait(false);
    }

    private static HttpResult Unavailable()
    {
        return new HttpResult(0, string.Empty, new PluginFailure
        {
            Code = PluginErrorCode.ApiUnavailable,
            StatusCode = 503,
            Message = "The subscription API is temporarily unavailable."
        });
    }

    private static bool IsSuccess(HttpStatusCode status)
    {
        return (int)status is >= 200 and < 300;
    }

    private static bool IsTransient(HttpStatusCode status) => ErrorCatalog.IsTransientStatus((int)status);

    private static PluginErrorCode ErrorFromStatus(HttpStatusCode status, string body)
    {
        var parsed = CodeFromBody(body);
        if (parsed.HasValue)
        {
            return parsed.Value;
        }

        return ErrorCatalog.FromHttpStatus((int)status);
    }

    /// <summary>
    /// Reads the human-readable "message" from an error envelope, so the
    /// administrator sees the backend's specific explanation instead of a
    /// generic "unexpected response" for codes the plugin does not map yet.
    /// </summary>
    /// <param name="body">Response body.</param>
    /// <returns>The message, or null when the body has none.</returns>
    private static string? MessageFromBody(string body)
    {
        if (string.IsNullOrWhiteSpace(body))
        {
            return null;
        }

        try
        {
            using var document = JsonDocument.Parse(body);
            if (!document.RootElement.TryGetProperty("message", out var message) || message.ValueKind != JsonValueKind.String)
            {
                return null;
            }

            var text = message.GetString()?.Trim();
            return string.IsNullOrEmpty(text) ? null : text;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static PluginErrorCode? CodeFromBody(string body)
    {
        if (string.IsNullOrWhiteSpace(body))
        {
            return null;
        }

        try
        {
            using var document = JsonDocument.Parse(body);
            if (!document.RootElement.TryGetProperty("error", out var error) || error.ValueKind != JsonValueKind.String)
            {
                return null;
            }

            var code = ErrorCatalog.FromApiCode(error.GetString());
            return code == PluginErrorCode.Unknown ? null : code;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static T? TryDeserialize<T>(string body)
        where T : class
    {
        if (string.IsNullOrWhiteSpace(body))
        {
            return null;
        }

        try
        {
            return JsonSerializer.Deserialize<T>(body, JsonOptions);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static SubscriptionSnapshot ToSnapshot(SubscriptionPayload? payload)
    {
        if (payload is null)
        {
            return new SubscriptionSnapshot { Entitled = false, Status = "UNKNOWN" };
        }

        return new SubscriptionSnapshot
        {
            Entitled = payload.Entitled,
            Status = string.IsNullOrWhiteSpace(payload.Status) ? "UNKNOWN" : payload.Status,
            PlanCode = payload.Plan ?? string.Empty,
            PlanName = string.IsNullOrWhiteSpace(payload.PlanName) ? payload.Plan ?? string.Empty : payload.PlanName,
            CurrentPeriodEnd = payload.CurrentPeriodEnd,
            Quota = payload.Quota,
            Used = payload.Used,
            Remaining = payload.Remaining
        };
    }

    private static int TtlSeconds(int suggested)
    {
        var configured = Config?.EntitlementCacheSeconds ?? 300;
        var seconds = suggested > 0 ? Math.Min(suggested, configured > 0 ? configured : suggested) : configured;
        return Math.Clamp(seconds > 0 ? seconds : 300, 15, 3600);
    }

    private static string SubscriptionBaseUrl(PluginConfiguration config)
    {
        return "https://wokejelly.nekostash.com";
    }

    private static string StatusFor(PluginErrorCode code)
    {
        return code switch
        {
            PluginErrorCode.InvalidApiKey => "invalid_key",
            PluginErrorCode.SubscriptionRequired => "subscription_required",
            PluginErrorCode.SubscriptionExpired => "subscription_expired",
            PluginErrorCode.ServerNotRegistered => "server_not_registered",
            PluginErrorCode.ServerActivationLimit => "server_limit",
            PluginErrorCode.ServerAuthenticationFailed => "server_auth_failed",
            PluginErrorCode.ApiKeyAlreadyBound => "api_key_bound",
            PluginErrorCode.ServerAlreadyRegistered => "server_already_registered",
            PluginErrorCode.ApiQuotaExceeded => "quota_exceeded",
            PluginErrorCode.RateLimited => "rate_limited",
            PluginErrorCode.ApiUnavailable => "api_unavailable",
            PluginErrorCode.AccountSuspended => "account_suspended",
            PluginErrorCode.NotConfigured => "unconfigured",
            _ => "error"
        };
    }

    private static ActivationResult Failure(PluginErrorCode code)
    {
        return new ActivationResult { Success = false, Error = code, Message = DescribeStatic(code) };
    }

    private static string DescribeStatic(PluginErrorCode code)
    {
        return code == PluginErrorCode.NotConfigured
            ? "Configure a subscription API key in the plugin settings."
            : "Activation failed.";
    }

    private void UpdateState(string status, string error, bool? entitled, string? planName)
    {
        var config = Config;
        if (config is null)
        {
            return;
        }

        try
        {
            config.ConnectionStatus = status;
            config.LastError = error ?? string.Empty;
            if (entitled.HasValue)
            {
                config.Entitled = entitled.Value;
                config.LastValidatedAt = DateTimeOffset.UtcNow.ToString("O", System.Globalization.CultureInfo.InvariantCulture);
            }

            if (!string.IsNullOrWhiteSpace(planName))
            {
                config.PlanName = planName!;
            }

            Plugin.Instance?.UpdateConfiguration(config);
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "WokeJellyfinPro could not persist connection state");
        }
    }

    private sealed record HttpResult(int StatusCode, string Body, PluginFailure? Failure);
}
