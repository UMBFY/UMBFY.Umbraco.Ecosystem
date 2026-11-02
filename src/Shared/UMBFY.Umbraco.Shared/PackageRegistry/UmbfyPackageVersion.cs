using System.Reflection;

namespace UMBFY.Umbraco.Shared.PackageRegistry;

/// <summary>Resolves an installed package version from an assembly without duplicating version literals.</summary>
public static class UmbfyPackageVersion
{
    public static string FromAssembly(Assembly assembly)
    {
        ArgumentNullException.ThrowIfNull(assembly);

        string? informational = assembly
            .GetCustomAttribute<AssemblyInformationalVersionAttribute>()
            ?.InformationalVersion;

        if (!string.IsNullOrWhiteSpace(informational))
        {
            // Strip common Source Link / commit suffixes: "1.0.0+abc123"
            int plus = informational.IndexOf('+', StringComparison.Ordinal);
            return plus > 0 ? informational[..plus] : informational.Trim();
        }

        Version? version = assembly.GetName().Version;
        if (version is null)
        {
            return "0.0.0";
        }

        // Prefer three-part package-style versions when revision is zero.
        if (version.Revision <= 0)
        {
            return $"{version.Major}.{version.Minor}.{version.Build}";
        }

        return version.ToString();
    }

    public static string FromType(Type type) => FromAssembly(type.Assembly);
}
