namespace UMBFY.Umbraco.EnvironmentManager.Domain.Cluster;

/// <summary>Detects mixed Umbraco / package versions across cluster nodes.</summary>
public static class VersionCompatibilityEvaluator
{
    public static (bool Compatible, IReadOnlyList<string> Warnings) Evaluate(IReadOnlyList<EnvironmentNode> nodes)
    {
        var confirmed = nodes.Where(n => n.ObservationKind == NodeObservationKind.Confirmed).ToArray();
        if (confirmed.Length == 0)
        {
            return (false, ["No confirmed nodes observed — cannot establish version compatibility."]);
        }

        var warnings = new List<string>();
        string[] umbracoVersions = confirmed
            .Select(n => n.UmbracoVersion)
            .Where(v => !string.IsNullOrWhiteSpace(v))
            .Select(v => v!)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();
        string[] packageVersions = confirmed
            .Select(n => n.PackageVersion)
            .Where(v => !string.IsNullOrWhiteSpace(v))
            .Select(v => v!)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();

        if (umbracoVersions.Length == 0)
        {
            warnings.Add("Umbraco version not reported by confirmed nodes.");
        }
        else if (umbracoVersions.Length > 1)
        {
            warnings.Add("Umbraco version mismatch across cluster nodes: " + string.Join(", ", umbracoVersions));
        }

        if (packageVersions.Length == 0)
        {
            warnings.Add("Package version not reported by confirmed nodes.");
        }
        else if (packageVersions.Length > 1)
        {
            warnings.Add(
                "Environment Manager version mismatch across cluster nodes: " + string.Join(", ", packageVersions));
        }

        // A successful health probe must not override version incompatibility.
        bool compatible = warnings.Count == 0;
        return (compatible, warnings);
    }
}
