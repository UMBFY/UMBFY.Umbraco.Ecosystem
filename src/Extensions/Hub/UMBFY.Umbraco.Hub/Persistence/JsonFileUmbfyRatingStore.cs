using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Hosting;
using UMBFY.Umbraco.Shared.Ratings;

namespace UMBFY.Umbraco.Hub.Persistence;

/// <summary>JSON-file rating store under umbraco/Data/UMBFY.Hub/ratings.json.</summary>
public sealed class JsonFileUmbfyRatingStore : IUmbfyRatingStore
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };

    private readonly string _filePath;
    private readonly SemaphoreSlim _gate = new(1, 1);

    public JsonFileUmbfyRatingStore(IHostEnvironment hostEnvironment)
    {
        ArgumentNullException.ThrowIfNull(hostEnvironment);
        _filePath = UmbfyHubDataPaths.RatingsFile(hostEnvironment.ContentRootPath);
    }

    /// <summary>Test constructor with an explicit data file path.</summary>
    public JsonFileUmbfyRatingStore(string filePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
        _filePath = filePath;
    }

    public async Task<UmbfyPackageRating?> GetAsync(
        string packageId,
        string localUserKey,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(packageId);
        ArgumentException.ThrowIfNullOrWhiteSpace(localUserKey);

        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            List<UmbfyPackageRating> items = await ReadUnlockedAsync(cancellationToken).ConfigureAwait(false);
            return items.Find(item =>
                string.Equals(item.PackageId, packageId, StringComparison.OrdinalIgnoreCase)
                && string.Equals(item.LocalUserKey, localUserKey, StringComparison.Ordinal));
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task UpsertAsync(UmbfyPackageRating rating, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(rating);
        if (rating.Stars is < 1 or > 5)
        {
            throw new ArgumentOutOfRangeException(nameof(rating), "Stars must be between 1 and 5.");
        }

        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            List<UmbfyPackageRating> items = await ReadUnlockedAsync(cancellationToken).ConfigureAwait(false);
            int index = items.FindIndex(item =>
                string.Equals(item.PackageId, rating.PackageId, StringComparison.OrdinalIgnoreCase)
                && string.Equals(item.LocalUserKey, rating.LocalUserKey, StringComparison.Ordinal));

            if (index < 0)
            {
                items.Add(rating);
            }
            else
            {
                UmbfyPackageRating existing = items[index];
                items[index] = new UmbfyPackageRating
                {
                    PackageId = rating.PackageId,
                    PackageVersion = rating.PackageVersion,
                    Stars = rating.Stars,
                    Comment = rating.Comment,
                    LocalUserKey = rating.LocalUserKey,
                    CreatedUtc = existing.CreatedUtc,
                    UpdatedUtc = rating.UpdatedUtc,
                };
            }

            await WriteUnlockedAsync(items, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<IReadOnlyList<UmbfyPackageRating>> ListForPackageAsync(
        string packageId,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(packageId);

        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            List<UmbfyPackageRating> items = await ReadUnlockedAsync(cancellationToken).ConfigureAwait(false);
            return items
                .Where(item => string.Equals(item.PackageId, packageId, StringComparison.OrdinalIgnoreCase))
                .OrderByDescending(item => item.UpdatedUtc)
                .ToArray();
        }
        finally
        {
            _gate.Release();
        }
    }

    private async Task<List<UmbfyPackageRating>> ReadUnlockedAsync(CancellationToken cancellationToken)
    {
        if (!File.Exists(_filePath))
        {
            return [];
        }

        await using FileStream stream = new(
            _filePath,
            FileMode.Open,
            FileAccess.Read,
            FileShare.Read,
            bufferSize: 4096,
            options: FileOptions.Asynchronous | FileOptions.SequentialScan);

        List<UmbfyPackageRating>? items = await JsonSerializer
            .DeserializeAsync<List<UmbfyPackageRating>>(stream, JsonOptions, cancellationToken)
            .ConfigureAwait(false);

        return items ?? [];
    }

    private async Task WriteUnlockedAsync(List<UmbfyPackageRating> items, CancellationToken cancellationToken)
    {
        string? directory = Path.GetDirectoryName(_filePath);
        if (!string.IsNullOrWhiteSpace(directory))
        {
            Directory.CreateDirectory(directory);
        }

        string tempPath = _filePath + ".tmp";
        await using (FileStream stream = new(
            tempPath,
            FileMode.Create,
            FileAccess.Write,
            FileShare.None,
            bufferSize: 4096,
            options: FileOptions.Asynchronous | FileOptions.SequentialScan))
        {
            await JsonSerializer.SerializeAsync(stream, items, JsonOptions, cancellationToken).ConfigureAwait(false);
            await stream.FlushAsync(cancellationToken).ConfigureAwait(false);
        }

        File.Copy(tempPath, _filePath, overwrite: true);
        File.Delete(tempPath);
    }
}
