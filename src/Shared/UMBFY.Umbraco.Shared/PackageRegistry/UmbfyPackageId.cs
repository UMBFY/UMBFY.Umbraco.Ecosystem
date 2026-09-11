using System.Text.RegularExpressions;

namespace UMBFY.Umbraco.Shared.PackageRegistry;

/// <summary>Validates and normalizes stable UMBFY package identifiers.</summary>
public static partial class UmbfyPackageId
{
    /// <summary>
    /// Stable package IDs must look like NuGet-style identifiers (letters, digits, dots, hyphens, underscores).
    /// Rejects path traversal and injection characters.
    /// </summary>
    [GeneratedRegex(@"^[A-Za-z][A-Za-z0-9._-]{1,127}$", RegexOptions.CultureInvariant)]
    private static partial Regex ValidIdPattern();

    public static bool IsValid(string? packageId)
    {
        if (string.IsNullOrWhiteSpace(packageId))
        {
            return false;
        }

        if (packageId.Contains("..", StringComparison.Ordinal)
            || packageId.Contains('/', StringComparison.Ordinal)
            || packageId.Contains('\\', StringComparison.Ordinal)
            || packageId.Contains(':', StringComparison.Ordinal))
        {
            return false;
        }

        return ValidIdPattern().IsMatch(packageId);
    }

    public static string RequireValid(string? packageId, string parameterName)
    {
        string value = Ensure.NotEmpty(packageId, parameterName);
        if (!IsValid(value))
        {
            throw new ArgumentException(
                $"Package ID '{value}' is invalid. Use a stable alphanumeric identifier without path characters.",
                parameterName);
        }

        return value;
    }
}
