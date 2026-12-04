using System;
using System.IO;
using System.Security.Cryptography;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using MediaBrowser.Common.Configuration;
using Microsoft.Extensions.Logging;

namespace Jellyfin.Plugin.WokeJellyfinPro.Services;

/// <summary>
/// Stores the installation identity in a dedicated JSON file under the plugin
/// configuration directory. The file is restricted to the owner on Unix hosts.
/// The values are generated once and reused across restarts and upgrades.
/// </summary>
public sealed class InstallationIdentityService : IInstallationIdentityService
{
    private const string DirectoryName = "WokeJellyfinPro";
    private const string FileName = "installation.json";

    private readonly IApplicationPaths _applicationPaths;
    private readonly ILogger<InstallationIdentityService> _logger;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private InstallationIdentity? _cached;

    /// <summary>
    /// Initializes a new instance of the <see cref="InstallationIdentityService"/> class.
    /// </summary>
    /// <param name="applicationPaths">Application paths.</param>
    /// <param name="logger">Logger.</param>
    public InstallationIdentityService(IApplicationPaths applicationPaths, ILogger<InstallationIdentityService> logger)
    {
        _applicationPaths = applicationPaths;
        _logger = logger;
    }

    private string IdentityPath => Path.Combine(_applicationPaths.PluginConfigurationsPath, DirectoryName, FileName);

    /// <inheritdoc />
    public async Task<InstallationIdentity> GetOrCreateAsync(CancellationToken cancellationToken)
    {
        if (_cached is not null)
        {
            return _cached;
        }

        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (_cached is not null)
            {
                return _cached;
            }

            var path = IdentityPath;
            if (File.Exists(path))
            {
                try
                {
                    await using var stream = File.OpenRead(path);
                    var loaded = await JsonSerializer.DeserializeAsync<InstallationIdentity>(stream, cancellationToken: cancellationToken)
                        .ConfigureAwait(false);
                    if (IsValid(loaded))
                    {
                        _cached = loaded!;
                        return _cached;
                    }

                    _logger.LogWarning("WokeJellyfinPro installation file is incomplete; generating new credentials");
                }
                catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException)
                {
                    _logger.LogWarning(ex, "WokeJellyfinPro could not read its installation file");
                }
            }

            var created = new InstallationIdentity
            {
                ServerId = "jf_" + Convert.ToHexString(RandomNumberGenerator.GetBytes(16)).ToLowerInvariant(),
                DeviceSecret = Base64UrlEncode(RandomNumberGenerator.GetBytes(32)),
                CreatedAtUtc = DateTimeOffset.UtcNow,
                DeviceSecretRotatedAtUtc = DateTimeOffset.UtcNow
            };

            await WriteAsync(created, cancellationToken).ConfigureAwait(false);
            _cached = created;
            _logger.LogInformation("WokeJellyfinPro generated installation credentials for {ServerId}", created.ServerId);
            return created;
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <inheritdoc />
    public async Task<InstallationIdentity> StoreRotatedSecretAsync(string newDeviceSecret, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(newDeviceSecret) || newDeviceSecret.Length < 32)
        {
            throw new ArgumentException("A device secret must be at least 32 characters", nameof(newDeviceSecret));
        }

        var current = _cached ?? await GetOrCreateAsync(cancellationToken).ConfigureAwait(false);

        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var identity = _cached ?? current;
            identity.DeviceSecret = newDeviceSecret.Trim();
            identity.DeviceSecretRotatedAtUtc = DateTimeOffset.UtcNow;
            await WriteAsync(identity, cancellationToken).ConfigureAwait(false);
            _cached = identity;
            return identity;
        }
        finally
        {
            _gate.Release();
        }
    }

    private async Task WriteAsync(InstallationIdentity identity, CancellationToken cancellationToken)
    {
        var path = IdentityPath;
        var directory = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        var temporary = path + ".tmp";
        await using (var stream = File.Create(temporary))
        {
            await JsonSerializer.SerializeAsync(stream, identity, new JsonSerializerOptions { WriteIndented = true }, cancellationToken)
                .ConfigureAwait(false);
        }

        if (!OperatingSystem.IsWindows())
        {
            try
            {
                File.SetUnixFileMode(temporary, UnixFileMode.UserRead | UnixFileMode.UserWrite);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or PlatformNotSupportedException)
            {
                _logger.LogDebug(ex, "WokeJellyfinPro could not restrict installation file permissions");
            }
        }

        File.Move(temporary, path, overwrite: true);
    }

    private static bool IsValid(InstallationIdentity? identity)
    {
        return identity is not null
            && !string.IsNullOrWhiteSpace(identity.ServerId)
            && !string.IsNullOrWhiteSpace(identity.DeviceSecret)
            && identity.DeviceSecret.Length >= 32;
    }

    private static string Base64UrlEncode(byte[] bytes)
    {
        return Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
    }
}
