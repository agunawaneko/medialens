using System;

namespace Jellyfin.Plugin.WokeJellyfinPro.Services;

/// <summary>
/// Persistent installation credentials. The device secret is sensitive and is
/// never placed in the plugin's public configuration object.
/// </summary>
public sealed class InstallationIdentity
{
    /// <summary>
    /// Gets or sets the server identifier (jf_...). This is an identifier, not a credential.
    /// </summary>
    public string ServerId { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the device secret used as proof of possession on every request.
    /// </summary>
    public string DeviceSecret { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets when the identity was first generated (UTC).
    /// </summary>
    public DateTimeOffset CreatedAtUtc { get; set; }

    /// <summary>
    /// Gets or sets when the device secret was last rotated (UTC).
    /// </summary>
    public DateTimeOffset DeviceSecretRotatedAtUtc { get; set; }
}
