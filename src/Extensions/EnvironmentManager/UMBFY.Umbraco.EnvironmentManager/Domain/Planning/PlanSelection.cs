namespace UMBFY.Umbraco.EnvironmentManager.Domain.Planning;

/// <summary>User/system selection of comparison differences for planning.</summary>
public sealed class PlanSelection
{
    public PlanSelection(PlanSelectionMode mode, IEnumerable<string>? differenceStableKeys = null)
    {
        Mode = mode;
        DifferenceStableKeys = (differenceStableKeys ?? Array.Empty<string>())
            .Where(k => !string.IsNullOrWhiteSpace(k))
            .Select(k => k.Trim())
            .Distinct(StringComparer.Ordinal)
            .OrderBy(k => k, StringComparer.Ordinal)
            .ToArray();

        if (mode == PlanSelectionMode.Selected && DifferenceStableKeys.Count == 0)
        {
            throw new ArgumentException("Selected mode requires at least one difference stable key.", nameof(differenceStableKeys));
        }
    }

    public static PlanSelection All() => new(PlanSelectionMode.All);

    public static PlanSelection Selected(IEnumerable<string> differenceStableKeys) =>
        new(PlanSelectionMode.Selected, differenceStableKeys);

    public PlanSelectionMode Mode { get; }

    public IReadOnlyList<string> DifferenceStableKeys { get; }

    public string FingerprintMaterial()
    {
        if (Mode == PlanSelectionMode.All)
        {
            return "all";
        }

        return "selected:" + string.Join(',', DifferenceStableKeys);
    }
}
