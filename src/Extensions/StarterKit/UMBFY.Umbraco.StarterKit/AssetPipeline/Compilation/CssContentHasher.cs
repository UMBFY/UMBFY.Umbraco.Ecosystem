using System.Security.Cryptography;
using System.Text;

namespace UMBFY.Umbraco.StarterKit.AssetPipeline.Compilation;

/// <summary>
/// Content-addressed hashing for emitted CSS bytes.
/// </summary>
public static class CssContentHasher
{
    public const int FileNameHashLength = 16;

    public static string ComputeSha256Hex(ReadOnlySpan<byte> bytes)
    {
        byte[] hash = SHA256.HashData(bytes);
        return Convert.ToHexString(hash).ToLowerInvariant();
    }

    public static string ComputeSha256Hex(string utf8Text) =>
        ComputeSha256Hex(Encoding.UTF8.GetBytes(utf8Text));

    public static string ToFileName(string fullSha256Hex)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(fullSha256Hex);
        if (fullSha256Hex.Length < FileNameHashLength)
        {
            throw new ArgumentException("Content hash is too short for a stable asset file name.", nameof(fullSha256Hex));
        }

        return "umbfy-theme." + fullSha256Hex[..FileNameHashLength] + ".css";
    }

    /// <summary>Content-addressed name for a theme's Custom JavaScript file.</summary>
    public static string ToScriptFileName(string fullSha256Hex) =>
        ToFileName(fullSha256Hex)[..^".css".Length] + ".js";

    public static string ToIntegrity(string fullSha256Hex) =>
        "sha256-" + Convert.ToBase64String(Convert.FromHexString(fullSha256Hex));
}
