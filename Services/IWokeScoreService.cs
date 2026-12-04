using System.Threading;
using System.Threading.Tasks;
using Jellyfin.Plugin.WokeJellyfinPro.Controllers;
using MediaBrowser.Controller.Entities;

namespace Jellyfin.Plugin.WokeJellyfinPro.Services;

/// <summary>
/// Resolves Woke Scores for Jellyfin items through the subscription-protected API.
/// </summary>
public interface IWokeScoreService
{
    /// <summary>
    /// Gets the score for a Jellyfin item id.
    /// </summary>
    /// <param name="itemId">Jellyfin item id.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Score response, or null when the item is unknown.</returns>
    Task<WokeScoreResponse?> GetScoreAsync(string itemId, CancellationToken cancellationToken);

    /// <summary>
    /// Gets the score for a library item.
    /// </summary>
    /// <param name="item">Library item.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Score response.</returns>
    Task<WokeScoreResponse?> GetScoreAsync(BaseItem item, CancellationToken cancellationToken);
}
