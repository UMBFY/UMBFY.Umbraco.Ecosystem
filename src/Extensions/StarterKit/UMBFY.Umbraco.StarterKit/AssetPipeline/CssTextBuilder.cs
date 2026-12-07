using System.Text;

namespace UMBFY.Umbraco.StarterKit.AssetPipeline;

/// <summary>
/// Line breaks for generated CSS, fixed to LF.
/// </summary>
/// <remarks>
/// <para>
/// <see cref="StringBuilder.AppendLine()"/> writes <see cref="Environment.NewLine"/>, which is CRLF on
/// Windows and LF elsewhere, and it cannot be configured per builder. Generated CSS therefore differed
/// by the operating system that produced it: the same theme compiled to different bytes on a Windows
/// host than on Linux.
/// </para>
/// <para>
/// That is worth avoiding for its own sake, not only because tests assert LF. Stylesheets are cached
/// and addressed by a hash of their content, so a build-host change was enough to alter every URL and
/// invalidate caches without a single token having changed. CSS treats LF as a line break everywhere,
/// so pinning it costs nothing.
/// </para>
/// </remarks>
internal static class CssTextBuilder
{
    /// <summary>The newline used by every generated stylesheet.</summary>
    internal const char Lf = '\n';

    /// <summary>Appends a LF line break.</summary>
    internal static StringBuilder AppendLf(this StringBuilder builder) =>
        builder.Append(Lf);

    /// <summary>Appends <paramref name="value"/> followed by a LF line break.</summary>
    internal static StringBuilder AppendLf(this StringBuilder builder, string value) =>
        builder.Append(value).Append(Lf);

    /// <summary>Appends <paramref name="value"/> followed by a LF line break.</summary>
    internal static StringBuilder AppendLf(this StringBuilder builder, char value) =>
        builder.Append(value).Append(Lf);
}
