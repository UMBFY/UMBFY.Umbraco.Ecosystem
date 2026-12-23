using UMBFY.Umbraco.ContentStudio.Discovery.Models;

namespace UMBFY.Umbraco.ContentStudio.ComponentIntelligence;

/// <summary>
/// Multi-dimension generation readiness. Distinguishes supported capability from resolved values.
/// Mandatory deterministic properties are not Ready unless a valid value can be determined.
/// </summary>
internal static class ComponentReadinessEvaluator
{
    public static ComponentGenerationReadiness Evaluate(
        IReadOnlyList<ComponentPropertyIntelligence> properties,
        IReadOnlyList<ComponentPlacementConstraint> placements,
        IReadOnlyList<ComponentDependencyNode> dependencies,
        ContentTypeProfile? settingsType = null,
        bool settingsTypeMissing = false)
    {
        var reasons = new List<string>();
        var actions = new List<string>();

        if (properties.Count == 0)
        {
            return new ComponentGenerationReadiness
            {
                Overall = GenerationReadiness.NotReady,
                TextGeneration = GenerationReadiness.NotReady,
                MandatoryProperties = GenerationReadiness.NotReady,
                Settings = GenerationReadiness.NotApplicable,
                References = GenerationReadiness.NotApplicable,
                NestedComposition = GenerationReadiness.NotApplicable,
                ValidationConstraints = GenerationReadiness.NotApplicable,
                PlacementCompatibility = GenerationReadiness.NotApplicable,
                BlocksAutomaticComposition = true,
                Reasons = ["No properties discovered on this type."],
                RequiredEditorActions = ["Add generatable properties or choose another component."],
            };
        }

        var textProps = properties.Where(p =>
            p.GenerationClass == PropertyGenerationClass.AiGeneratable).ToArray();
        var mandatory = properties.Where(p => p.Mandatory).ToArray();
        var mandatoryUnsupported = mandatory.Where(p =>
            p.GenerationClass == PropertyGenerationClass.Unsupported).ToArray();
        var mandatoryDeterministic = mandatory.Where(p =>
            p.GenerationClass == PropertyGenerationClass.DeterministicallyConfigurable).ToArray();
        var mandatoryUnresolvedDeterministic = mandatoryDeterministic
            .Where(p => !p.ValueResolved && !p.HasDefaultValueHint).ToArray();
        var references = properties.Where(p =>
            p.GenerationClass == PropertyGenerationClass.ReferenceSelectionRequired).ToArray();
        var mandatoryReferences = references.Where(p => p.Mandatory).ToArray();
        var nested = properties.Where(p =>
            p.Kind is PropertyEditorKind.BlockGrid or PropertyEditorKind.BlockList).ToArray();
        var unknownValidation = properties.Where(p =>
            p.Mandatory
            && !string.IsNullOrWhiteSpace(p.ValidationRegExp)
            && !p.ValueResolved).ToArray();
        bool unknownPlacement = placements.Any(p =>
            p.AcceptedAreas.Any(a => a.Acceptance == AreaAcceptanceKind.Unknown)
            || (p.AllowAtRoot is null && p.AllowInAreas is null && p.EditorKind == PropertyEditorKind.BlockGrid));
        bool prohibitedOnly = placements.Count > 0
            && placements.All(p =>
                p.AllowAtRoot == false
                && p.AllowInAreas == false
                && p.AcceptedAreas.All(a => a.Acceptance != AreaAcceptanceKind.Allowed));
        bool dependencyTruncated = dependencies.Any(d => d.Truncated || d.CycleDetected);

        string text = textProps.Length == 0
            ? GenerationReadiness.NotReady
            : GenerationReadiness.Ready;
        if (textProps.Length == 0)
            reasons.Add("No AI-generatable text properties.");

        string mandatoryStatus;
        if (mandatoryUnsupported.Length > 0)
        {
            mandatoryStatus = GenerationReadiness.NotReady;
            reasons.Add($"{mandatoryUnsupported.Length} mandatory unsupported editor(s) block automatic generation.");
            actions.Add("Replace or manually fill mandatory unsupported fields before composition.");
        }
        else if (mandatoryUnresolvedDeterministic.Length > 0)
        {
            mandatoryStatus = GenerationReadiness.Partial;
            reasons.Add(
                $"{mandatoryUnresolvedDeterministic.Length} mandatory deterministic field(s) lack a resolvable value or default.");
            actions.Add("Supply valid values for mandatory deterministic fields (or configure discoverable defaults).");
        }
        else if (mandatory.Any(p =>
                     p.GenerationClass is PropertyGenerationClass.HumanInputRequired
                         or PropertyGenerationClass.ReferenceSelectionRequired))
        {
            mandatoryStatus = GenerationReadiness.Partial;
            reasons.Add("Mandatory fields require human input or reference selection.");
            actions.Add("Complete mandatory human/reference fields before marking the block ready.");
        }
        else
        {
            mandatoryStatus = GenerationReadiness.Ready;
        }

        string settingsStatus = GenerationReadiness.NotApplicable;
        if (settingsTypeMissing)
        {
            settingsStatus = GenerationReadiness.NotReady;
            reasons.Add("Referenced settings element type is missing from the schema catalogue.");
            actions.Add("Restore the settings element type or remove the block settings binding before composing.");
        }
        else if (settingsType is not null)
        {
            var settingsProps = settingsType.Properties.Select(p =>
            {
                (string generationClass, string reason) = PropertyGenerationClassifier.Classify(p);
                return new ComponentPropertyIntelligence
                {
                    Key = p.Key,
                    Alias = p.Alias,
                    Name = p.Name,
                    DataTypeKey = p.DataTypeKey,
                    DataTypeUpdatedUtc = p.DataTypeUpdatedUtc,
                    PropertyEditorAlias = p.PropertyEditorAlias,
                    Kind = p.Kind,
                    Supported = p.Supported,
                    UnsupportedReason = p.UnsupportedReason,
                    Mandatory = p.Mandatory,
                    ValidationRegExp = p.ValidationRegExp,
                    Variations = p.Variations,
                    Constraints = p.Constraints,
                    GenerationClass = generationClass,
                    GenerationClassReason = reason,
                    HasDefaultValueHint = false,
                    ValueResolved = false,
                };
            }).ToArray();

            if (settingsProps.Any(p => p.Mandatory && p.GenerationClass == PropertyGenerationClass.Unsupported))
            {
                settingsStatus = GenerationReadiness.NotReady;
                reasons.Add("Settings element has mandatory unsupported properties.");
                actions.Add("Resolve mandatory settings fields manually; automatic composition is blocked.");
            }
            else if (settingsProps.Any(p =>
                         p.Mandatory
                         && p.GenerationClass is not PropertyGenerationClass.AiGeneratable
                         && !p.HasDefaultValueHint))
            {
                settingsStatus = GenerationReadiness.Partial;
                reasons.Add("Settings element has unresolved mandatory requirements.");
                actions.Add("Complete required settings properties.");
            }
            else if (settingsProps.All(p => !p.Mandatory))
            {
                // Optional settings can stay empty: the block renders with its own defaults.
                settingsStatus = GenerationReadiness.Ready;
            }
            else
            {
                settingsStatus = GenerationReadiness.Partial;
                reasons.Add("Settings element has mandatory text that must be written.");
            }
        }

        string referencesStatus;
        if (mandatoryReferences.Length > 0)
        {
            referencesStatus = GenerationReadiness.NotReady;
            reasons.Add($"{mandatoryReferences.Length} mandatory reference field(s) require human selection.");
            actions.Add("Select content/media/link references for mandatory pickers.");
        }
        else if (references.Length > 0)
        {
            referencesStatus = GenerationReadiness.Partial;
            reasons.Add($"{references.Length} optional reference field(s) require human selection when used.");
        }
        else
        {
            referencesStatus = GenerationReadiness.NotApplicable;
        }

        string nestedStatus;
        if (nested.Length > 0)
        {
            nestedStatus = GenerationReadiness.Partial;
            reasons.Add("Nested Block Grid/List structure is catalogued; composition generation is a later M4 milestone.");
            if (dependencyTruncated)
            {
                nestedStatus = GenerationReadiness.NotReady;
                reasons.Add("Nested dependency traversal hit a cycle or bound; automatic composition is blocked.");
                actions.Add("Simplify nested Block Grid/List dependencies or raise known bounds intentionally.");
            }
        }
        else
        {
            nestedStatus = GenerationReadiness.NotApplicable;
        }

        string validationStatus;
        if (unknownValidation.Length > 0)
        {
            validationStatus = GenerationReadiness.Partial;
            reasons.Add("Mandatory fields with validation patterns lack resolved values.");
            actions.Add("Provide values that satisfy property validation rules.");
        }
        else
        {
            validationStatus = GenerationReadiness.Ready;
        }

        string placementStatus;
        if (prohibitedOnly)
        {
            placementStatus = GenerationReadiness.NotReady;
            reasons.Add("Placement is prohibited in all discovered Block Grid/List registrations.");
            actions.Add("Allow the component at root or in an area before composing.");
        }
        else if (unknownPlacement)
        {
            placementStatus = GenerationReadiness.NotReady;
            reasons.Add("One or more area placement constraints are unknown; automatic composition is blocked.");
            actions.Add("Inspect Data Type configuration so area allowances are explicit.");
        }
        else if (placements.Count == 0)
        {
            placementStatus = GenerationReadiness.NotApplicable;
        }
        else
        {
            placementStatus = GenerationReadiness.Ready;
        }

        bool blocks = mandatoryUnsupported.Length > 0
            || mandatoryReferences.Length > 0
            || unknownPlacement
            || prohibitedOnly
            || dependencyTruncated
            || settingsTypeMissing
            || settingsStatus == GenerationReadiness.NotReady
            || (text == GenerationReadiness.NotReady
                && nested.Length == 0
                && references.Length == 0
                && mandatoryDeterministic.Length == 0);

        string overall;
        string[] dimensions =
        [
            text,
            mandatoryStatus,
            settingsStatus,
            referencesStatus,
            nestedStatus,
            validationStatus,
            placementStatus,
        ];
        if (dimensions.Any(d => d == GenerationReadiness.NotReady))
            overall = GenerationReadiness.NotReady;
        else if (dimensions.Any(d => d == GenerationReadiness.Partial)
                 || text == GenerationReadiness.Ready && references.Length > 0)
            overall = GenerationReadiness.Partial;
        else if (text == GenerationReadiness.Ready
                 && mandatoryStatus == GenerationReadiness.Ready
                 && (settingsStatus is GenerationReadiness.Ready or GenerationReadiness.NotApplicable)
                 && (referencesStatus is GenerationReadiness.Ready or GenerationReadiness.NotApplicable)
                 && (nestedStatus is GenerationReadiness.Ready or GenerationReadiness.NotApplicable))
            overall = GenerationReadiness.Ready;
        else if (text == GenerationReadiness.Ready)
            overall = GenerationReadiness.Partial;
        else
            overall = GenerationReadiness.NotReady;

        if (overall == GenerationReadiness.Ready && reasons.Count == 0)
            reasons.Add("All discovered fields are AI-generatable or deterministically configurable with resolved constraints.");

        return new ComponentGenerationReadiness
        {
            Overall = overall,
            TextGeneration = text,
            MandatoryProperties = mandatoryStatus,
            Settings = settingsStatus,
            References = referencesStatus,
            NestedComposition = nestedStatus,
            ValidationConstraints = validationStatus,
            PlacementCompatibility = placementStatus,
            BlocksAutomaticComposition = blocks || overall == GenerationReadiness.NotReady,
            Reasons = reasons.Distinct().ToArray(),
            RequiredEditorActions = actions.Distinct().ToArray(),
        };
    }
}
