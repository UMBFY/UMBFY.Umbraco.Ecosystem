using System.Text.RegularExpressions;

namespace UMBFY.Ecosystem.Application.Services;

/// <summary>One UMBFY package and version in an anonymous usage report.</summary>
public sealed record AnonymousUsagePackage(string Id, string Version);

/// <summary>
/// What a website that opted in to "Share anonymous usage statistics" sends, about once a week: a random id it made
/// itself, the Umbraco and Hub versions, the environment name and its UMBFY packages. Nothing that identifies the site.
/// </summary>
public sealed class AnonymousUsageReportRequest
{
    public Guid AnonymousId { get; init; }

    public string? UmbracoVersion { get; init; }

    public string? HubVersion { get; init; }

    public string? Environment { get; init; }

    public IReadOnlyList<AnonymousUsagePackage>? Packages { get; init; }
}

/// <summary>Validation and normalisation of anonymous usage reports (pure).</summary>
public static partial class AnonymousUsageRules
{
    public const int MaxPackages = 40;
    public const int MaxLength = 64;

    public static readonly IReadOnlyList<string> Environments = ["Production", "Staging", "Development", "Unknown"];

    /// <summary>Package ids look like <c>UMBFY.Umbraco.StarterKit</c>; versions like SemVer. Anything else is refused.</summary>
    [GeneratedRegex(@"^[A-Za-z][A-Za-z0-9_.\-]{0,63}$", RegexOptions.CultureInvariant)]
    private static partial Regex PackageIdPattern();

    [GeneratedRegex(@"^[0-9A-Za-z][0-9A-Za-z.+\-]{0,63}$", RegexOptions.CultureInvariant)]
    private static partial Regex VersionPattern();

    public static IReadOnlyList<string> Validate(AnonymousUsageReportRequest? request)
    {
        if (request is null)
        {
            return ["A report is required."];
        }

        List<string> errors = [];
        if (request.AnonymousId == Guid.Empty)
        {
            errors.Add("anonymousId is required.");
        }

        if (request.UmbracoVersion is { } u && !VersionPattern().IsMatch(u.Trim()))
        {
            errors.Add("umbracoVersion is invalid.");
        }

        if (request.HubVersion is { } h && !VersionPattern().IsMatch(h.Trim()))
        {
            errors.Add("hubVersion is invalid.");
        }

        if (request.Packages is null || request.Packages.Count == 0)
        {
            errors.Add("packages is required.");
        }
        else if (request.Packages.Count > MaxPackages)
        {
            errors.Add($"packages has more than {MaxPackages} entries.");
        }
        else if (request.Packages.Any(p => p is null
            || string.IsNullOrWhiteSpace(p.Id) || !PackageIdPattern().IsMatch(p.Id.Trim())
            || string.IsNullOrWhiteSpace(p.Version) || !VersionPattern().IsMatch(p.Version.Trim())))
        {
            errors.Add("packages has an invalid entry.");
        }

        return errors;
    }

    /// <summary>The environment as one of <see cref="Environments"/> (anything else is <c>Unknown</c>).</summary>
    public static string NormalizeEnvironment(string? environment) =>
        Environments.FirstOrDefault(e => string.Equals(e, environment?.Trim(), StringComparison.OrdinalIgnoreCase)) ?? "Unknown";

    /// <summary>"18.0.1" → "18"; unknown → "Unknown".</summary>
    public static string Major(string? version)
    {
        string v = version?.Trim() ?? string.Empty;
        int dot = v.IndexOf('.', StringComparison.Ordinal);
        string major = dot > 0 ? v[..dot] : v;
        return major.Length > 0 && major.All(char.IsDigit) ? major : "Unknown";
    }
}
