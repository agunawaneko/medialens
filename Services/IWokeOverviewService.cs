using System.Threading;
using System.Threading.Tasks;
using MediaBrowser.Controller.Entities;

namespace Jellyfin.Plugin.WokeJellyfinPro.Services;

/// <summary>
/// Writes the Wokeometer woke description into an item's overview metadata.
/// </summary>
public interface IWokeOverviewService
{
    /// <summary>
    /// Stores the description, marked with a <c>WOKE:</c> prefix, above the
    /// item's existing synopsis in its overview, and locks the overview field
    /// so Jellyfin metadata refreshes cannot replace it.
    /// </summary>
    /// <param name="item">The library item to update.</param>
    /// <param name="description">The woke description; an empty value changes nothing.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns><c>true</c> when the stored item was updated.</returns>
    Task<bool> ApplyAsync(BaseItem item, string? description, CancellationToken cancellationToken);
}
