using UMBFY.Umbraco.EnvironmentManager.Domain.Comparison;

namespace UMBFY.Umbraco.EnvironmentManager.Domain.Impact;

/// <summary>Maps ENV-03 difference state + field evidence to ChangeNature.</summary>
public static class ChangeNatureClassifier
{
    private static readonly string[] StructuralRemovePathHints =
    [
        ".properties[",
        "orphanProperties[",
        "compositions[",
        "allowedTemplates[",
        "propertyGroups[",
    ];

    public static ChangeNature Classify(EnvironmentDifference difference, IReadOnlyList<DestructiveChange> destructiveChanges)
    {
        return difference.State switch
        {
            DifferenceState.Added => ChangeNature.Additive,
            DifferenceState.Removed => ChangeNature.Destructive,
            DifferenceState.Conflict => ChangeNature.Conflict,
            DifferenceState.Unknown => ChangeNature.Unknown,
            DifferenceState.Modified when destructiveChanges.Count > 0 => ChangeNature.Destructive,
            DifferenceState.Modified => ChangeNature.Modification,
            _ => ChangeNature.Unknown,
        };
    }

    /// <summary>
    /// Detects field-level destructions when promoting Source → Target.
    /// ENV-03 <see cref="FieldChangeType.Added"/> means the field exists only on Target
    /// (absent from Source), so applying Source would remove it from Target.
    /// </summary>
    public static IReadOnlyList<DestructiveChange> DetectDestructiveFieldChanges(EnvironmentDifference difference)
    {
        if (difference.State != DifferenceState.Modified)
        {
            return Array.Empty<DestructiveChange>();
        }

        var list = new List<DestructiveChange>();
        foreach (FieldDifference field in difference.FieldDifferences)
        {
            // Target-only structural field → removed by promoting Source.
            if (field.ChangeType != FieldChangeType.Added)
            {
                continue;
            }

            string path = field.Path;
            if (path.Contains("compositions[", StringComparison.OrdinalIgnoreCase))
            {
                list.Add(new DestructiveChange("CompositionRemoved", "Composition reference removed from schema.", path));
            }
            else if (path.Contains(".properties[", StringComparison.OrdinalIgnoreCase)
                     || path.Contains("orphanProperties[", StringComparison.OrdinalIgnoreCase)
                     || path.Contains("propertyGroups[", StringComparison.OrdinalIgnoreCase))
            {
                list.Add(new DestructiveChange("PropertyRemoved", "Property removed from schema definition.", path));
            }
            else if (path.Contains("allowedTemplates[", StringComparison.OrdinalIgnoreCase)
                     || path.Contains("defaultTemplateAlias", StringComparison.OrdinalIgnoreCase))
            {
                list.Add(new DestructiveChange("TemplateReferenceRemoved", "Template reference removed.", path));
            }
            else if (StructuralRemovePathHints.Any(h => path.Contains(h, StringComparison.OrdinalIgnoreCase)))
            {
                list.Add(new DestructiveChange("StructuralFieldRemoved", "Structural field removed.", path));
            }
        }

        return list
            .GroupBy(d => d.Code + "|" + (d.EvidencePath ?? string.Empty), StringComparer.Ordinal)
            .Select(g => g.First())
            .OrderBy(d => d.Code, StringComparer.Ordinal)
            .ThenBy(d => d.EvidencePath, StringComparer.Ordinal)
            .ToArray();
    }

    public static bool HasMandatoryTrueChange(EnvironmentDifference difference) =>
        difference.FieldDifferences.Any(f =>
            f.ChangeType == FieldChangeType.Changed
            && f.Path.Contains("mandatory", StringComparison.OrdinalIgnoreCase)
            && string.Equals(f.SourceValue, "true", StringComparison.OrdinalIgnoreCase)
            && string.Equals(f.TargetValue, "false", StringComparison.OrdinalIgnoreCase));
}
