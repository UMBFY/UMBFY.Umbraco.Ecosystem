using System.Text;
using System.Text.RegularExpressions;

namespace UMBFY.Umbraco.ContentGuard.WhereUsed;

/// <summary>
/// Formats an immutable CG-01 dependency path for editor display without mutating the domain path.
/// </summary>
public static partial class DependencyPathDisplayFormatter
{
    [GeneratedRegex(@"\[(\d+)\]", RegexOptions.CultureInvariant)]
    private static partial Regex IndexTokenRegex();

    public static string Format(string? path)
    {
        if (string.IsNullOrWhiteSpace(path))
            return string.Empty;

        var parts = path.Split('.', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (parts.Length == 0)
            return string.Empty;

        var sb = new StringBuilder();
        for (var i = 0; i < parts.Length; i++)
        {
            if (i > 0)
                sb.Append(" → ");

            var part = parts[i];
            var match = IndexTokenRegex().Match(part);
            if (match.Success)
            {
                var alias = part[..match.Index];
                sb.Append(alias);
                sb.Append(' ');
                sb.Append('(');
                sb.Append(match.Groups[1].Value);
                sb.Append(')');
            }
            else
            {
                sb.Append(part);
            }
        }

        return sb.ToString();
    }
}
