using System;

namespace Jellyfin.Plugin.WokeJellyfinPro.Services;

/// <summary>
/// Exponential backoff with jitter for transient API failures. Permanent
/// authorization errors are never retried by the caller.
/// </summary>
public static class RetryPolicy
{
    /// <summary>Maximum attempts, including the first one.</summary>
    public const int MaxAttempts = 3;

    /// <summary>
    /// Computes the delay before the next attempt.
    /// </summary>
    /// <param name="attempt">The attempt that just failed (1-based).</param>
    /// <param name="retryAfter">Optional Retry-After from the server.</param>
    /// <param name="jitterMilliseconds">Jitter to add; defaults to a random 0-250 ms.</param>
    /// <returns>The delay.</returns>
    public static TimeSpan NextDelay(int attempt, TimeSpan? retryAfter = null, int? jitterMilliseconds = null)
    {
        var safeAttempt = Math.Clamp(attempt, 1, 10);
        var jitter = jitterMilliseconds ?? Random.Shared.Next(0, 250);
        var backoffMilliseconds = Math.Min(
            60_000,
            (400 * Math.Pow(2, safeAttempt - 1)) + jitter);
        var backoff = TimeSpan.FromMilliseconds(backoffMilliseconds);

        if (retryAfter.HasValue && retryAfter.Value > TimeSpan.Zero && retryAfter.Value <= TimeSpan.FromSeconds(10))
        {
            return retryAfter.Value;
        }

        return backoff;
    }
}
