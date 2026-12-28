using System.Text.Json;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace UMBFY.Umbraco.SiteTransfer.Licensing;

/// <summary>
/// Stores the signed license envelope under the Umbraco data directory.
/// Envelope is signed material (not a private key); still restrict file permissions via host ACLs.
/// </summary>
public sealed class FileSiteTransferLicenseStore : ISiteTransferLicenseStore
{
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = false };
    private readonly IHostEnvironment _hostEnvironment;
    private readonly ILogger<FileSiteTransferLicenseStore> _logger;

    public FileSiteTransferLicenseStore(
        IHostEnvironment hostEnvironment,
        ILogger<FileSiteTransferLicenseStore> logger)
    {
        _hostEnvironment = hostEnvironment;
        _logger = logger;
    }

    public async Task<string?> GetEnvelopeAsync(CancellationToken cancellationToken = default)
    {
        LicenseActivationRecord? record = await GetActivationRecordAsync(cancellationToken).ConfigureAwait(false);
        return record?.EnvelopeJson;
    }

    public async Task SaveEnvelopeAsync(string envelopeJson, string activatedBy, CancellationToken cancellationToken = default)
    {
        var record = new LicenseActivationRecord
        {
            EnvelopeJson = envelopeJson,
            ActivatedUtc = DateTimeOffset.UtcNow,
            ActivatedBy = activatedBy?.Trim() ?? "unknown",
        };
        string path = GetPath();
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        string json = JsonSerializer.Serialize(record, JsonOptions);
        await File.WriteAllTextAsync(path, json, cancellationToken).ConfigureAwait(false);
        _logger.LogInformation(
            "ENV-14 license activation persisted by {Actor} (envelope length={Length})",
            record.ActivatedBy,
            envelopeJson.Length);
    }

    public Task ClearAsync(CancellationToken cancellationToken = default)
    {
        string path = GetPath();
        if (File.Exists(path))
        {
            File.Delete(path);
        }

        return Task.CompletedTask;
    }

    public async Task<LicenseActivationRecord?> GetActivationRecordAsync(CancellationToken cancellationToken = default)
    {
        string path = GetPath();
        if (!File.Exists(path))
        {
            return null;
        }

        try
        {
            string json = await File.ReadAllTextAsync(path, cancellationToken).ConfigureAwait(false);
            return JsonSerializer.Deserialize<LicenseActivationRecord>(json, JsonOptions);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogWarning(ex, "Failed to read Site Transfer license store.");
            return null;
        }
    }

    private string GetPath()
    {
        string root = Path.Combine(_hostEnvironment.ContentRootPath, "umbraco", "Data");
        // The former package name: activated licences are stored here.
        return Path.Combine(root, "UMBFY", "EnvironmentManager", "license.json");
    }
}
