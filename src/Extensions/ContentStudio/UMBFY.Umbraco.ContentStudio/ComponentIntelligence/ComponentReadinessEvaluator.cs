using UMBFY.Umbraco.ContentStudio.Discovery.Models;
using UMBFY.Umbraco.ContentStudio.PageContent;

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
        bool settingsTypeMissing = false,
        bool holdsOtherBlocks = false)
    {
        var reasons = new List<string>();
        var actions = new List<string>();

        if (properties.Count == 0 && !holdsOtherBlocks)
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
        // The reviewer picks pictures and links before the page is created, so a required one does not stand in the way.
        var chosenInReview = references.Where(p => p.Mandatory && (IsPicture(p) || PageLinks.KindOf(p) is not null)).ToArray();
        var mandatoryReferences = references.Where(p => p.Mandatory).Except(chosenInReview).ToArray();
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

        // A row, a list of cards or a picture has no text of its own and still belongs on a page.
        string? withoutText = textProps.Length > 0 ? null
            : holdsOtherBlocks ? "Layout block: it holds other blocks and has no text of its own."
            : nested.Length > 0 ? "Its text is in the items of the list inside it."
            : references.Any(IsPicture) ? "Shows a picture and has no text of its own."
            : references.Any(p => PageLinks.KindOf(p) is not null) ? "Holds a link and has no text of its own."
            : properties.Any(p => p.Kind is PropertyEditorKind.ShortText or PropertyEditorKind.LongText) ? "Its fields are filled by an editor."
            : null;
        string text = textProps.Length > 0 ? GenerationReadiness.Ready
            : withoutText is null ? GenerationReadiness.NotReady
            : GenerationReadiness.NotApplicable;
        if (text != GenerationReadiness.Ready)
            reasons.Add(withoutText ?? "No AI-generatable text properties.");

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
        else if (mandatory.Except(chosenInReview).Any(p =>
                     p.Kind is not (PropertyEditorKind.BlockList or PropertyEditorKind.BlockGrid)
                     && p.GenerationClass is PropertyGenerationClass.HumanInputRequired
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
            actions.Add("Select content/link references for mandatory pickers.");
        }
        else if (chosenInReview.Length > 0)
        {
            referencesStatus = GenerationReadiness.Partial;
            reasons.Add($"{chosenInReview.Length} required picture(s) or link(s) to choose during review.");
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
            reasons.Add("Has a list of blocks inside. Its text is written one level deep; anything deeper is left for an editor.");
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
        else if (text != GenerationReadiness.NotReady
                 && mandatoryStatus == GenerationReadiness.Ready
                 && (settingsStatus is GenerationReadiness.Ready or GenerationReadiness.NotApplicable)
                 && (referencesStatus is GenerationReadiness.Ready or GenerationReadiness.NotApplicable)
                 && (nestedStatus is GenerationReadiness.Ready or GenerationReadiness.NotApplicable))
            overall = GenerationReadiness.Ready;
        else if (text != GenerationReadiness.NotReady)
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

    private static bool IsPicture(ComponentPropertyIntelligence property) =>
        property.PropertyEditorAlias == global::Umbraco.Cms.Core.Constants.PropertyEditors.Aliases.MediaPicker3;
}
