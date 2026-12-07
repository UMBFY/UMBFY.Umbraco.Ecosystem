namespace UMBFY.Umbraco.StarterKit.Components.Global;

public sealed record BreadcrumbItem(
    string Label,
    string? Href,
    bool IsCurrent);

public sealed record BreadcrumbTrail(
    IReadOnlyList<BreadcrumbItem> Items,
    bool IncludeStructuredData)
{
    public static BreadcrumbTrail Empty { get; } = new([], false);
}

public interface IBreadcrumbBuilder
{
    BreadcrumbTrail Build(
        IReadOnlyList<(string Label, string? Url)> ancestorsAndCurrent,
        bool includeStructuredData = false,
        IReadOnlySet<string>? excludedLabels = null);
}

public sealed class BreadcrumbBuilder : IBreadcrumbBuilder
{
    public BreadcrumbTrail Build(
        IReadOnlyList<(string Label, string? Url)> ancestorsAndCurrent,
        bool includeStructuredData = false,
        IReadOnlySet<string>? excludedLabels = null)
    {
        if (ancestorsAndCurrent.Count == 0)
        {
            return BreadcrumbTrail.Empty;
        }

        List<BreadcrumbItem> items = [];
        for (int i = 0; i < ancestorsAndCurrent.Count; i++)
        {
            (string label, string? url) = ancestorsAndCurrent[i];
            if (string.IsNullOrWhiteSpace(label))
            {
                continue;
            }

            if (excludedLabels is not null && excludedLabels.Contains(label))
            {
                continue;
            }

            bool isCurrent = i == ancestorsAndCurrent.Count - 1;
            string? href = isCurrent ? null : url;
            if (!isCurrent && string.IsNullOrWhiteSpace(href))
            {
                continue;
            }

            if (!isCurrent && href is not null &&
                (href.Contains("javascript:", StringComparison.OrdinalIgnoreCase) ||
                 href.Contains("data:", StringComparison.OrdinalIgnoreCase)))
            {
                continue;
            }

            items.Add(new BreadcrumbItem(label.Trim(), href, isCurrent));
        }

        return new BreadcrumbTrail(items, includeStructuredData && items.Count > 0);
    }
}
