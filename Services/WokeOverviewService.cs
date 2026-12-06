using System;
using System.Threading;
using System.Threading.Tasks;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Library;
using MediaBrowser.Model.Entities;
using Microsoft.Extensions.Logging;

namespace Jellyfin.Plugin.WokeJellyfinPro.Services;

/// <summary>
/// Stores the woke description at the top of the item's custom overview
/// metadata, marked with a <c>WOKE:</c> prefix and kept above the item's
/// original synopsis, then locks the overview field so Jellyfin metadata
/// refreshes cannot replace it.
/// </summary>
public sealed class WokeOverviewService : IWokeOverviewService
{
    private const string WokePrefix = "WOKE: ";
    private const string Separator = "\n\n----------\n\n";

    private readonly ILogger<WokeOverviewService> _logger;

    /// <summary>
    /// Initializes a new instance of the <see cref="WokeOverviewService"/> class.
    /// </summary>
    /// <param name="logger">Logger.</param>
    public WokeOverviewService(ILogger<WokeOverviewService> logger)
    {
        _logger = logger;
    }

    /// <inheritdoc />
    public async Task<bool> ApplyAsync(BaseItem item, string? description, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(item);

        var text = description?.Trim();
        if (string.IsNullOrEmpty(text))
        {
            return false;
        }

        var overview = ComposeOverview(text, ExtractSynopsis(item.Overview));
        var lockedFields = item.LockedFields;
        var overviewChanged = !string.Equals(item.Overview, overview, StringComparison.Ordinal);
        var lockMissing = Array.IndexOf(lockedFields, MetadataField.Overview) < 0;
        if (!overviewChanged && !lockMissing)
        {
            return false;
        }

        item.Overview = overview;
        if (lockMissing)
        {
            item.LockedFields = [.. lockedFields, MetadataField.Overview];
        }

        try
        {
            await item.UpdateToRepositoryAsync(ItemUpdateType.MetadataEdit, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogWarning(ex, "Could not store the Woke description in the overview of {ItemId}", item.Id);
            return false;
        }

        _logger.LogDebug("Stored the Woke description in the overview of {ItemId} and locked the field", item.Id);
        return true;
    }

    private static string ComposeOverview(string description, string? synopsis)
    {
        var woke = WokePrefix + description;
        return string.IsNullOrEmpty(synopsis)
            ? woke
            : woke + Separator + synopsis;
    }

    /// <summary>
    /// Returns the synopsis an item had before the plugin wrote its own block,
    /// so repeated writes replace the woke description instead of stacking or
    /// losing the original text.
    /// </summary>
    private static string? ExtractSynopsis(string? overview)
    {
        if (string.IsNullOrWhiteSpace(overview))
        {
            return null;
        }

        var current = overview.Trim();
        if (!current.StartsWith(WokePrefix, StringComparison.Ordinal))
        {
            return current;
        }

        var index = current.IndexOf(Separator, StringComparison.Ordinal);
        if (index < 0)
        {
            return null;
        }

        var synopsis = current[(index + Separator.Length)..].Trim();
        return synopsis.Length == 0 ? null : synopsis;
    }
}
