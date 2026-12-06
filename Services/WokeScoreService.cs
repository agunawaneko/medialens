using System;
using System.Collections.Concurrent;
using System.Globalization;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Jellyfin.Plugin.WokeJellyfinPro.Controllers;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Library;
using Microsoft.Extensions.Logging;

namespace Jellyfin.Plugin.WokeJellyfinPro.Services;

/// <summary>
/// Score lookup client. It preserves the WokeJellyfinPro payload contract while adding
/// subscription validation and device authentication headers. Failures never
/// throw into Jellyfin's library pipeline; they are reported on the response.
/// </summary>
public sealed class WokeScoreService : IWokeScoreService
{
    private static readonly ConcurrentDictionary<string, CacheEntry> ScoreCache = new(StringComparer.OrdinalIgnoreCase);
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

    private readonly ILibraryManager _libraryManager;
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly ISubscriptionService _subscriptionService;
    private readonly IInstallationIdentityService _identityService;
    private readonly IWokeOverviewService _overviewService;
    private readonly ILogger<WokeScoreService> _logger;

    /// <summary>
    /// Initializes a new instance of the <see cref="WokeScoreService"/> class.
    /// </summary>
    /// <param name="libraryManager">Library manager.</param>
    /// <param name="httpClientFactory">HTTP client factory.</param>
    /// <param name="subscriptionService">Subscription service.</param>
    /// <param name="identityService">Installation identity.</param>
    /// <param name="overviewService">Overview writer.</param>
    /// <param name="logger">Logger.</param>
    public WokeScoreService(
        ILibraryManager libraryManager,
        IHttpClientFactory httpClientFactory,
        ISubscriptionService subscriptionService,
        IInstallationIdentityService identityService,
        IWokeOverviewService overviewService,
        ILogger<WokeScoreService> logger)
    {
        _libraryManager = libraryManager;
        _httpClientFactory = httpClientFactory;
        _subscriptionService = subscriptionService;
        _identityService = identityService;
        _overviewService = overviewService;
        _logger = logger;
    }

    /// <inheritdoc />
    public async Task<WokeScoreResponse?> GetScoreAsync(string itemId, CancellationToken cancellationToken)
    {
        if (!Guid.TryParse(itemId, out var jellyfinItemId))
        {
            return null;
        }

        var item = _libraryManager.GetItemById(jellyfinItemId);
        return item is null ? null : await GetScoreAsync(item, cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<WokeScoreResponse?> GetScoreAsync(BaseItem item, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(item);

        var config = Plugin.Instance?.Configuration;
        if (config is null)
        {
            return Error(PluginErrorCode.NotConfigured);
        }

        var itemId = item.Id.ToString("N", CultureInfo.InvariantCulture);
        var communityRating = ResolveCommunityRating(item);
        var baseUrl = ScoreBaseUrl(config);
        if (string.IsNullOrWhiteSpace(config.SubscriptionApiKey) || baseUrl.Length == 0)
        {
            return Error(PluginErrorCode.NotConfigured, itemId);
        }

        var (provider, providerId) = ResolveProviderId(item);
        if (provider is null || providerId is null)
        {
            return new WokeScoreResponse
            {
                Found = false,
                ItemId = itemId,
                CommunityRating = communityRating,
                Reason = "no_provider_id"
            };
        }

        // Entitlement is cached for a short TTL; the backend still enforces it on
        // every score request, so a revoked key fails immediately.
        var entitlement = await _subscriptionService.GetEntitlementAsync(false, cancellationToken).ConfigureAwait(false);
        if (entitlement is null)
        {
            return Error(PluginErrorCode.ApiUnavailable, itemId);
        }

        if (!entitlement.Entitled)
        {
            var code = string.Equals(entitlement.Status, "EXPIRED", StringComparison.OrdinalIgnoreCase)
                ? PluginErrorCode.SubscriptionExpired
                : PluginErrorCode.SubscriptionRequired;
            return Error(code, itemId);
        }

        var cacheKey = string.Create(CultureInfo.InvariantCulture, $"{provider}:{providerId}");
        var cacheMinutes = Math.Max(0, config.CacheMinutes);
        if (cacheMinutes > 0 && ScoreCache.TryGetValue(cacheKey, out var cached) && cached.ExpiresAtUtc > DateTimeOffset.UtcNow)
        {
            var cachedResponse = cached.Response with { ItemId = itemId, Cached = true, CommunityRating = communityRating };
            await _overviewService.ApplyAsync(item, cachedResponse.Description, cancellationToken).ConfigureAwait(false);
            return cachedResponse;
        }

        var identity = await _identityService.GetOrCreateAsync(cancellationToken).ConfigureAwait(false);
        var requestUrl = string.Create(
            CultureInfo.InvariantCulture,
            $"{baseUrl}/api/v1/score/movie/{Uri.EscapeDataString(providerId)}");

        try
        {
            var client = _httpClientFactory.CreateClient(ServiceRegistrator.HttpClientName);
            using var request = new HttpRequestMessage(HttpMethod.Get, requestUrl);
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", config.SubscriptionApiKey.Trim());
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
            request.Headers.TryAddWithoutValidation("X-Jellyfin-Server-ID", identity.ServerId);
            request.Headers.TryAddWithoutValidation("X-Jellyfin-Device-Proof", identity.DeviceSecret);

            var timeoutSeconds = Math.Clamp(config.RequestTimeoutSeconds, 1, 60);
            using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeoutCts.CancelAfter(TimeSpan.FromSeconds(timeoutSeconds));

            using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, timeoutCts.Token)
                .ConfigureAwait(false);

            if (response.StatusCode == HttpStatusCode.NotFound)
            {
                var notFound = new WokeScoreResponse
                {
                    Found = false,
                    ItemId = itemId,
                    CommunityRating = communityRating,
                    Provider = provider,
                    ProviderId = providerId,
                    Reason = "not_found"
                };
                if (!config.EnableWokeDescription)
                {
                    await _overviewService.RevertAsync(item, cancellationToken).ConfigureAwait(false);
                }
                Cache(cacheKey, notFound, cacheMinutes);
                return notFound;
            }

            if (!response.IsSuccessStatusCode)
            {
                var body = await response.Content.ReadAsStringAsync(timeoutCts.Token).ConfigureAwait(false);
                var code = MapError(response.StatusCode, body);
                if (config.DiagnosticLogging)
                {
                    _logger.LogWarning(
                        "WokeJellyfinPro score lookup for {ProviderId} failed with {StatusCode}: {Code}",
                        providerId,
                        (int)response.StatusCode,
                        code);
                }

                if (code == PluginErrorCode.InvalidApiKey || code == PluginErrorCode.ServerAuthenticationFailed)
                {
                    _subscriptionService.InvalidateCache();
                }

                return Error(code, itemId);
            }

            await using var stream = await response.Content.ReadAsStreamAsync(timeoutCts.Token).ConfigureAwait(false);
            using var document = await JsonDocument.ParseAsync(stream, cancellationToken: timeoutCts.Token).ConfigureAwait(false);
            var root = document.RootElement;

            var scoreResponse = new WokeScoreResponse
            {
                Found = true,
                ItemId = itemId,
                Provider = provider,
                ProviderId = providerId,
                Title = GetString(root, "title"),
                Description = GetString(root, "description"),
                Year = GetInt(root, "year"),
                Score = GetInt(root, "score"),
                ImdbScore = GetDouble(root, "imdb_score"),
                CommunityRating = communityRating,
                TmdbScore = GetDouble(root, "tmdb_score"),
                ImdbId = GetString(root, "imdb_id"),
                TmdbId = GetInt(root, "tmdb_id"),
                Type = GetString(root, "type"),
                SourceUrl = BuildSourceUrl(baseUrl, GetString(root, "imdb_id"))
            };

            await _overviewService.ApplyAsync(item, scoreResponse.Description, cancellationToken).ConfigureAwait(false);
            Cache(cacheKey, scoreResponse, cacheMinutes);
            return scoreResponse;
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            _logger.LogWarning("WokeJellyfinPro score request timed out for {ProviderId}", providerId);
            return Error(PluginErrorCode.ApiUnavailable, itemId);
        }
        catch (HttpRequestException ex)
        {
            _logger.LogWarning("WokeJellyfinPro could not reach the score API: {Message}", ex.Message);
            return Error(PluginErrorCode.ApiUnavailable, itemId);
        }
        catch (JsonException)
        {
            _logger.LogWarning("WokeJellyfinPro received invalid JSON for {ProviderId}", providerId);
            return Error(PluginErrorCode.ApiUnavailable, itemId);
        }
    }

    private static WokeScoreResponse Error(PluginErrorCode code, string? itemId = null)
    {
        return new WokeScoreResponse
        {
            Found = false,
            ItemId = itemId,
            Reason = code.ToString().ToUpperInvariant(),
            Error = code.ToString().ToUpperInvariant(),
            ErrorMessage = ErrorCatalog.Describe(code)
        };
    }

    private static PluginErrorCode MapError(HttpStatusCode status, string body)
    {
        var code = ErrorCatalog.FromApiCode(ParseApiCode(body));
        return code != PluginErrorCode.Unknown ? code : ErrorCatalog.FromHttpStatus((int)status);
    }

    private static string? ParseApiCode(string body)
    {
        if (string.IsNullOrWhiteSpace(body))
        {
            return null;
        }

        try
        {
            return JsonSerializer.Deserialize<ApiErrorPayload>(body, JsonOptions)?.Error;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static void Cache(string key, WokeScoreResponse response, int cacheMinutes)
    {
        if (cacheMinutes <= 0)
        {
            return;
        }

        ScoreCache[key] = new CacheEntry(response, DateTimeOffset.UtcNow.AddMinutes(cacheMinutes));
    }

    private (string? Provider, string? ProviderId) ResolveProviderId(BaseItem item)
    {
        BaseItem? current = item;
        for (var depth = 0; depth < 5 && current is not null; depth++)
        {
            if (current.ProviderIds.TryGetValue("Imdb", out var imdb) && !string.IsNullOrWhiteSpace(imdb))
            {
                return ("Imdb", imdb.Trim());
            }

            if (current.ProviderIds.TryGetValue("Tmdb", out var tmdb) && !string.IsNullOrWhiteSpace(tmdb))
            {
                return ("Tmdb", tmdb.Trim());
            }

            if (current.ParentId == Guid.Empty)
            {
                break;
            }

            current = _libraryManager.GetItemById(current.ParentId);
        }

        return (null, null);
    }

    /// <summary>
    /// Reads the rating Jellyfin stores on the item, walking up to the series
    /// for episodes that have none of their own.
    /// </summary>
    private double? ResolveCommunityRating(BaseItem item)
    {
        BaseItem? current = item;
        for (var depth = 0; depth < 5 && current is not null; depth++)
        {
            if (current.CommunityRating is float rating && rating > 0)
            {
                return Math.Round((double)rating);
            }

            if (current.ParentId == Guid.Empty)
            {
                break;
            }

            current = _libraryManager.GetItemById(current.ParentId);
        }

        return null;
    }

    private static string ScoreBaseUrl(PluginConfiguration config)
    {
        return "https://wokejelly.nekostash.com";
    }

    private static string? BuildSourceUrl(string baseUrl, string? imdbId)
    {
        if (string.IsNullOrWhiteSpace(imdbId))
        {
            return baseUrl;
        }

        return string.Format(CultureInfo.InvariantCulture, "{0}/titles?search={1}", baseUrl, Uri.EscapeDataString(imdbId));
    }

    private static string? GetString(JsonElement element, string propertyName)
    {
        return element.TryGetProperty(propertyName, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;
    }

    private static int? GetInt(JsonElement element, string propertyName)
    {
        if (element.TryGetProperty(propertyName, out var value)
            && value.ValueKind == JsonValueKind.Number
            && value.TryGetInt32(out var number))
        {
            return number;
        }

        return null;
    }

    private static double? GetDouble(JsonElement element, string propertyName)
    {
        if (element.TryGetProperty(propertyName, out var value)
            && value.ValueKind == JsonValueKind.Number
            && value.TryGetDouble(out var number))
        {
            return number;
        }

        return null;
    }

    private sealed record CacheEntry(WokeScoreResponse Response, DateTimeOffset ExpiresAtUtc);
}
