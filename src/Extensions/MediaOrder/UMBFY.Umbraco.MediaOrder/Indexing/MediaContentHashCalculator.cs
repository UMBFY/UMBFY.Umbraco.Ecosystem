using System.Security.Cryptography;

namespace UMBFY.Umbraco.MediaOrder.Indexing;

/// <summary>
/// Streaming SHA-256 helper for media content fingerprinting.
/// Never loads an entire file into memory — hashes incrementally from a stream so
/// large media files do not inflate the managed heap.
/// </summary>
public static class MediaContentHashCalculator
{
    public const string AlgorithmName = "SHA256";

    private const int BufferSize = 81920;

    /// <summary>
    /// Computes a lowercase hex SHA-256 digest by reading the stream incrementally.
    /// The caller owns the stream lifetime.
    /// </summary>
    public static async Task<string> ComputeAsync(Stream stream, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(stream);

        using var sha = SHA256.Create();
        byte[] buffer = new byte[BufferSize];
        int read;
        while ((read = await stream.ReadAsync(buffer.AsMemory(0, BufferSize), cancellationToken).ConfigureAwait(false)) > 0)
        {
            sha.TransformBlock(buffer, 0, read, null, 0);
        }

        sha.TransformFinalBlock([], 0, 0);
        return Convert.ToHexString(sha.Hash ?? []).ToLowerInvariant();
    }

    /// <summary>Synchronous streaming variant for callers already on a background thread.</summary>
    public static string Compute(Stream stream)
    {
        ArgumentNullException.ThrowIfNull(stream);
        return Convert.ToHexString(SHA256.HashData(stream)).ToLowerInvariant();
    }
}
