using System.Text.Json;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using UMBFY.Umbraco.Hub.Persistence;
using UMBFY.Umbraco.Shared.Ecosystem;

namespace UMBFY.Umbraco.Hub.Ecosystem;

/// <summary>Persists Ecosystem installation secrets under umbraco/Data/UMBFY.Hub/ecosystem-install.json.</summary>
public sealed class UmbfyEcosystemInstallStore
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    };

    private readonly string _filePath;
    private readonly IOptions<UmbfyEcosystemOptions> _options;
    private readonly SemaphoreSlim _gate = new(1, 1);

    public UmbfyEcosystemInstallStore(IHostEnvironment hostEnvironment, IOptions<UmbfyEcosystemOptions> options)
    {
        ArgumentNullException.ThrowIfNull(hostEnvironment);
        _options = options ?? throw new ArgumentNullException(nameof(options));
        _filePath = UmbfyHubDataPaths.EcosystemInstallFile(hostEnvironment.ContentRootPath);
    }

    public UmbfyEcosystemInstallStore(string filePath, IOptions<UmbfyEcosystemOptions> options)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
        _options = options ?? throw new ArgumentNullException(nameof(options));
        _filePath = filePath;
    }

    public async Task<UmbfyEcosystemInstallState?> LoadAsync(CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (!File.Exists(_filePath))
            {
                return null;
            }

            await using FileStream stream = File.OpenRead(_filePath);
            return await JsonSerializer.DeserializeAsync<UmbfyEcosystemInstallState>(stream, JsonOptions, cancellationToken)
                .ConfigureAwait(false);
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task SaveAsync(UmbfyEcosystemInstallState state, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(state);
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            string? directory = Path.GetDirectoryName(_filePath);
            if (!string.IsNullOrWhiteSpace(directory))
            {
                Directory.CreateDirectory(directory);
            }

            string tempPath = _filePath + ".tmp";
            await using (FileStream stream = File.Create(tempPath))
            {
                await JsonSerializer.SerializeAsync(stream, state, JsonOptions, cancellationToken).ConfigureAwait(false);
            }

            File.Copy(tempPath, _filePath, overwrite: true);
            File.Delete(tempPath);

            UmbfyEcosystemOptions options = _options.Value;
            options.InstallationId = state.InstallationId;
            options.InstallationKey = state.InstallationKey;
            options.Credential = state.Credential;
            options.OrganizationId = state.OrganizationId;
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task ApplyToOptionsAsync(CancellationToken cancellationToken = default)
    {
        UmbfyEcosystemInstallState? state = await LoadAsync(cancellationToken).ConfigureAwait(false);
        if (state is null)
        {
            return;
        }

        UmbfyEcosystemOptions options = _options.Value;
        options.InstallationId = state.InstallationId;
        options.InstallationKey = state.InstallationKey;
        options.Credential = state.Credential;
        options.OrganizationId = state.OrganizationId;
    }
}

public sealed class UmbfyEcosystemInstallState
{
    public Guid InstallationId { get; set; }

    public Guid InstallationKey { get; set; }

    public string Credential { get; set; } = string.Empty;

    public Guid OrganizationId { get; set; }
}
