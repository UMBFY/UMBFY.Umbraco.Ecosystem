using System.Diagnostics;
using System.Security.Cryptography;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using UMBFY.Umbraco.StarterKit.Core;

namespace UMBFY.Umbraco.StarterKit.AssetPipeline.Storage;

/// <summary>
/// Production-safe local filesystem storage under a configured trusted root.
/// </summary>
public sealed class LocalFileAssetStorageProvider : ISharedAssetStorageProvider
{
    private readonly string _root;
    private readonly ILogger<LocalFileAssetStorageProvider> _logger;
    private readonly AssetPipelineDiagnostics _diagnostics;

    public LocalFileAssetStorageProvider(
        IOptions<StarterKitOptions> options,
        ILogger<LocalFileAssetStorageProvider> logger,
        AssetPipelineDiagnostics diagnostics)
    {
        _logger = logger;
        _diagnostics = diagnostics;
        string configured = options.Value.AssetStorageRoot;
        if (string.IsNullOrWhiteSpace(configured))
        {
            configured = Path.Combine(Path.GetTempPath(), "umbfy-starterkit-assets");
        }

        _root = Path.GetFullPath(configured);
        Directory.CreateDirectory(_root);
    }

    /// <summary>Test helper constructor with explicit root.</summary>
    public LocalFileAssetStorageProvider(string root, AssetPipelineDiagnostics? diagnostics = null)
    {
        _root = Path.GetFullPath(root);
        Directory.CreateDirectory(_root);
        _logger = Microsoft.Extensions.Logging.Abstractions.NullLogger<LocalFileAssetStorageProvider>.Instance;
        _diagnostics = diagnostics ?? new AssetPipelineDiagnostics();
    }

    public AssetStorageCapabilities Capabilities => AssetStorageCapabilities.LocalDev;

    public async Task WriteAsync(string path, Stream content, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(content);
        string relative = AssetPathValidation.NormalizeRelativePath(path);
        string fullPath = ResolveSafeFullPath(relative);
        string? directory = Path.GetDirectoryName(fullPath);
        if (directory is not null)
        {
            Directory.CreateDirectory(directory);
        }

        Stopwatch sw = Stopwatch.StartNew();
        string tempPath = fullPath + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            await using (FileStream fs = new(
                           tempPath,
                           FileMode.CreateNew,
                           FileAccess.Write,
                           FileShare.None,
                           bufferSize: 64 * 1024,
                           options: FileOptions.Asynchronous | FileOptions.SequentialScan))
            {
                await content.CopyToAsync(fs, cancellationToken).ConfigureAwait(false);
                await fs.FlushAsync(cancellationToken).ConfigureAwait(false);
            }

            // Idempotent: if destination already exists with identical content, drop temp.
            if (File.Exists(fullPath))
            {
                if (await FilesEqualAsync(tempPath, fullPath, cancellationToken).ConfigureAwait(false))
                {
                    File.Delete(tempPath);
                    sw.Stop();
                    _diagnostics.RecordAssetWrite(sw.Elapsed);
                    return;
                }

                throw new InvalidOperationException(
                    $"Immutable asset '{relative}' already exists with different content.");
            }

            File.Move(tempPath, fullPath);

            // Read-after-write verification
            if (!File.Exists(fullPath))
            {
                throw new IOException($"Asset write verification failed for '{relative}'.");
            }
        }
        catch
        {
            TryDelete(tempPath);
            throw;
        }
        finally
        {
            sw.Stop();
            _diagnostics.RecordAssetWrite(sw.Elapsed);
        }

        _logger.LogInformation("Wrote immutable asset {AssetPath}", relative);
    }

    public Task<Stream?> OpenReadAsync(string path, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        string relative = AssetPathValidation.NormalizeRelativePath(path);
        string fullPath = ResolveSafeFullPath(relative);
        if (!File.Exists(fullPath))
        {
            return Task.FromResult<Stream?>(null);
        }

        Stream stream = new FileStream(
            fullPath,
            FileMode.Open,
            FileAccess.Read,
            FileShare.Read,
            bufferSize: 64 * 1024,
            options: FileOptions.Asynchronous | FileOptions.SequentialScan);
        return Task.FromResult<Stream?>(stream);
    }

    public Task<bool> ExistsAsync(string path, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        string relative = AssetPathValidation.NormalizeRelativePath(path);
        return Task.FromResult(File.Exists(ResolveSafeFullPath(relative)));
    }

    public Task<AssetObjectMetadata?> GetMetadataAsync(string path, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        string relative = AssetPathValidation.NormalizeRelativePath(path);
        string fullPath = ResolveSafeFullPath(relative);
        if (!File.Exists(fullPath))
        {
            return Task.FromResult<AssetObjectMetadata?>(null);
        }

        FileInfo info = new(fullPath);
        string contentType = Path.GetExtension(relative).ToLowerInvariant() switch
        {
            ".css" => "text/css; charset=utf-8",
            ".js" => "text/javascript; charset=utf-8",
            _ => "application/json; charset=utf-8",
        };
        return Task.FromResult<AssetObjectMetadata?>(new AssetObjectMetadata(
            relative,
            info.Length,
            contentType,
            info.CreationTimeUtc,
            ContentHash: null));
    }

    public async Task<bool> VerifyIntegrityAsync(
        string path,
        string expectedSha256Hex,
        CancellationToken cancellationToken = default)
    {
        await using Stream? stream = await OpenReadAsync(path, cancellationToken).ConfigureAwait(false);
        if (stream is null)
        {
            return false;
        }

        byte[] hash = await SHA256.HashDataAsync(stream, cancellationToken).ConfigureAwait(false);
        string actual = Convert.ToHexString(hash).ToLowerInvariant();
        return string.Equals(actual, expectedSha256Hex, StringComparison.OrdinalIgnoreCase);
    }

    public Task DeleteAsync(string path, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        string relative = AssetPathValidation.NormalizeRelativePath(path);
        string fullPath = ResolveSafeFullPath(relative);
        if (File.Exists(fullPath))
        {
            File.Delete(fullPath);
        }

        return Task.CompletedTask;
    }

    public string? TryResolvePublicUrl(string path) => null;

    private string ResolveSafeFullPath(string relative)
    {
        string combined = Path.GetFullPath(Path.Combine(_root, relative.Replace('/', Path.DirectorySeparatorChar)));
        string rootWithSep = _root.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
        if (!combined.StartsWith(rootWithSep, StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(combined, _root, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("Path traversal rejected.");
        }

        return combined;
    }

    private static async Task<bool> FilesEqualAsync(string left, string right, CancellationToken cancellationToken)
    {
        await using FileStream a = File.OpenRead(left);
        await using FileStream b = File.OpenRead(right);
        if (a.Length != b.Length)
        {
            return false;
        }

        byte[] bufferA = new byte[8192];
        byte[] bufferB = new byte[8192];
        while (true)
        {
            int readA = await a.ReadAsync(bufferA, cancellationToken).ConfigureAwait(false);
            int readB = await b.ReadAsync(bufferB, cancellationToken).ConfigureAwait(false);
            if (readA != readB)
            {
                return false;
            }

            if (readA == 0)
            {
                return true;
            }

            if (!bufferA.AsSpan(0, readA).SequenceEqual(bufferB.AsSpan(0, readB)))
            {
                return false;
            }
        }
    }

    private static void TryDelete(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
        catch
        {
            // best-effort cleanup
        }
    }
}
