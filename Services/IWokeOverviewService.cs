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
    /// <param name="description">The woke description; an empty value changes nothing when enabled.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns><c>true</c> when the stored item was updated.</returns>
    Task<bool> ApplyAsync(BaseItem item, string? description, CancellationToken cancellationToken);

    /// <summary>
    /// Stores or removes the woke description depending on <paramref name="enabled"/>.
    /// </summary>
    /// <param name="item">The library item to update.</param>
    /// <param name="description">The woke description.</param>
    /// <param name="enabled">Whether the woke description should be added.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns><c>true</c> when the stored item was updated.</returns>
    Task<bool> ApplyAsync(BaseItem item, string? description, bool enabled, CancellationToken cancellationToken);

    /// <summary>
    /// Removes any woke description previously added by the plugin and restores
    /// the item's original overview, unlocking the overview field.
    /// </summary>
    /// <param name="item">The library item to update.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns><c>true</c> when the stored item was updated.</returns>
    Task<bool> RemoveAsync(BaseItem item, CancellationToken cancellationToken);

    /// <summary>
    /// Removes any woke description previously added by the plugin and restores
    /// the item's original overview, unlocking the overview field.
    /// </summary>
    /// <param name="item">The library item to update.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns><c>true</c> when the stored item was updated.</returns>
    Task<bool> RevertAsync(BaseItem item, CancellationToken cancellationToken);

    /// <summary>
    /// Removes any woke description previously added by the plugin and restores
    /// the item's original overview, unlocking the overview field.
    /// </summary>
    /// <param name="item">The library item to update.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns><c>true</c> when the stored item was updated.</returns>
    Task<bool> RestoreAsync(BaseItem item, CancellationToken cancellationToken);

    /// <summary>
    /// Removes any woke description previously added by the plugin and restores
    /// the item's original overview, unlocking the overview field.
    /// </summary>
    /// <param name="item">The library item to update.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns><c>true</c> when the stored item was updated.</returns>
    Task<bool> ClearAsync(BaseItem item, CancellationToken cancellationToken);
}