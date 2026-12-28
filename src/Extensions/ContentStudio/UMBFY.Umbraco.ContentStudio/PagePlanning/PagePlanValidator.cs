using System.Text.Json;
using UMBFY.Umbraco.ContentStudio.ComponentIntelligence;
using UMBFY.Umbraco.ContentStudio.Discovery.Models;

namespace UMBFY.Umbraco.ContentStudio.PagePlanning;

/// <summary>
/// Deterministic validation of AI (or manually edited) page plans against scoped Component Intelligence.
/// Validates the entire plan graph. Unknown / invalid configurations are never silently accepted.
/// Mandatory unresolved requirements are always derived server-side.
/// </summary>
public static class PagePlanValidator
{
    public const int MaxDepth = 8;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
    };

    private static readonly HashSet<string> AllowedActions = new(StringComparer.Ordinal)
    {
        PagePlanSectionActions.ProposeNew,
        PagePlanSectionActions.Preserve,
        PagePlanSectionActions.Improve,
        PagePlanSectionActions.Reorder,
        PagePlanSectionActions.RecommendRemoval,
    };

    public static PagePlanValidationResult ValidateProviderOutput(
        string outputJson,
        PagePlanSubmitRequest request,
        ScopedComponentIntelligenceCatalogue scoped,
        string lifecycleState = PagePlanLifecycleStates.ReadyForReview)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(scoped);

        if (string.IsNullOrWhiteSpace(outputJson))
            return Reject(["Provider returned empty page-plan output."], retryable: true);

        ProviderPagePlanDto? raw;
        try
        {
            raw = JsonSerializer.Deserialize<ProviderPagePlanDto>(outputJson, JsonOptions);
        }
        catch (JsonException)
        {
            return Reject(["Provider page-plan JSON could not be parsed."], retryable: true);
        }

        if (raw is null)
            return Reject(["Provider page-plan JSON was empty."], retryable: true);

        var mapErrors = new List<string>();
        PagePlanDocument mapped = MapRaw(raw, request, scoped, lifecycleState, mapErrors);
        if (mapErrors.Count > 0)
            return Reject(mapErrors, retryable: true);

        return ValidateDocument(mapped, request, scoped);
    }

    public static PagePlanValidationResult ValidateDocument(
        PagePlanDocument plan,
        PagePlanSubmitRequest request,
        ScopedComponentIntelligenceCatalogue scoped)
    {
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(scoped);

        var errors = new List<string>();
        var warnings = new List<string>();
        var unresolved = new List<string>();

        if (!string.Equals(plan.SchemaFingerprint, scoped.SchemaFingerprint, StringComparison.Ordinal))
            errors.Add("Page plan schema fingerprint does not match the current scoped catalogue.");

        if (plan.TargetDocumentTypeKey == Guid.Empty
            || plan.TargetDocumentTypeKey != request.TargetDocumentTypeKey)
        {
            errors.Add("Target document type identity is missing or does not match the authorized request.");
        }

        if (scoped.CompositionProperties.Count == 0)
            errors.Add("Scoped catalogue has no Block Grid/List composition properties for the target.");

        if (plan.Sections.Count == 0)
            errors.Add("Page plan must include at least one section.");
        if (plan.Sections.Count > PagePlanJsonSchemaBuilder.MaxSections)
            errors.Add($"Page plan exceeds maximum section count ({PagePlanJsonSchemaBuilder.MaxSections}).");

        // Improve-existing actions are not supported until authored block discovery ships.
        if (string.Equals(request.IntentKind, PagePlanIntentKinds.ImproveExisting, StringComparison.Ordinal)
            && !PagePlanImproveExistingPolicy.Enabled)
        {
            errors.Add(PagePlanImproveExistingPolicy.Message);
        }

        var byId = new Dictionary<string, PagePlanSection>(StringComparer.Ordinal);
        var validatedSections = new List<PagePlanSection>();
        bool executable = true;

        foreach (PagePlanSection section in plan.Sections.OrderBy(s => s.SortOrder).ThenBy(s => s.ClientTempId, StringComparer.Ordinal))
        {
            if (string.IsNullOrWhiteSpace(section.ClientTempId))
            {
                errors.Add("Section clientTempId is missing.");
                executable = false;
                continue;
            }

            if (!byId.TryAdd(section.ClientTempId, section))
            {
                errors.Add($"Section clientTempId '{section.ClientTempId}' is duplicated.");
                executable = false;
                continue;
            }

            if (!AllowedActions.Contains(section.Action))
            {
                errors.Add($"Section '{section.ClientTempId}' has an unsupported action '{section.Action}'.");
                executable = false;
            }
            else if (!string.Equals(section.Action, PagePlanSectionActions.ProposeNew, StringComparison.Ordinal)
                     && !PagePlanImproveExistingPolicy.Enabled)
            {
                errors.Add(
                    $"Section '{section.ClientTempId}' action '{section.Action}' requires improve-existing discovery which is deferred.");
                executable = false;
            }

            ComponentIntelligenceEntry? component = scoped.AllowedComponents
                .FirstOrDefault(c => c.Key == section.ContentElementTypeKey);
            if (component is null || section.ContentElementTypeKey == Guid.Empty)
            {
                errors.Add($"Section '{section.ClientTempId}' references a component that is not allowed in scope.");
                executable = false;
                continue;
            }

            if (!component.AiMayUse)
            {
                errors.Add($"Section '{section.ClientTempId}' uses '{component.Name}', which is switched off for AI.");
                executable = false;
                continue;
            }

            DocumentCompositionProperty? composition = ResolveComposition(section, request, scoped, errors);
            if (composition is null)
            {
                executable = false;
                continue;
            }

            BlockEditorIntelligence? editor = scoped.BlockEditors
                .FirstOrDefault(e => e.DataTypeKey == composition.DataTypeKey);
            BlockTypeIntelligence? registration = editor?.Blocks
                .FirstOrDefault(b => b.ContentElementTypeKey == section.ContentElementTypeKey);
            if (editor is null || registration is null)
            {
                errors.Add($"Section '{section.ClientTempId}' is not registered on the target Data Type.");
                executable = false;
                continue;
            }

            if (registration.ColumnSpanOptionsUnknown)
            {
                errors.Add($"Section '{section.ClientTempId}' targets a registration with unknown column-span constraints.");
                executable = false;
            }

            string placement = string.IsNullOrWhiteSpace(section.PlacementKind) ? "root" : section.PlacementKind.Trim();
            if (string.Equals(placement, "root", StringComparison.Ordinal))
            {
                if (section.ParentClientTempId is not null)
                {
                    errors.Add($"Section '{section.ClientTempId}' root placement must not declare a parent.");
                    executable = false;
                }

                if (section.AreaKey is Guid areaOnRoot && areaOnRoot != Guid.Empty)
                {
                    errors.Add($"Section '{section.ClientTempId}' root placement must not declare an areaKey.");
                    executable = false;
                }

                if (registration.AllowAtRoot == false)
                {
                    errors.Add($"Section '{section.ClientTempId}' is not allowed at root for this registration.");
                    executable = false;
                }
            }
            else if (string.Equals(placement, "area", StringComparison.Ordinal))
            {
                if (registration.AllowInAreas == false)
                {
                    errors.Add($"Section '{section.ClientTempId}' violates native AllowInAreas semantics.");
                    executable = false;
                }

                if (section.AreaKey is null || section.AreaKey == Guid.Empty)
                {
                    errors.Add($"Section '{section.ClientTempId}' area placement requires an areaKey.");
                    executable = false;
                }

                if (string.IsNullOrWhiteSpace(section.ParentClientTempId))
                {
                    errors.Add($"Section '{section.ClientTempId}' area placement requires a parentClientTempId.");
                    executable = false;
                }
            }
            else
            {
                errors.Add($"Section '{section.ClientTempId}' has an unsupported placementKind.");
                executable = false;
            }

            if (section.ColumnSpan is int span and > 0)
            {
                if (registration.ColumnSpanOptionsUnknown)
                {
                    errors.Add($"Section '{section.ClientTempId}' cannot assert a columnSpan against unknown options.");
                    executable = false;
                }
                else if (registration.ColumnSpanOptions.Count > 0
                         && !registration.ColumnSpanOptions.Contains(span))
                {
                    errors.Add($"Section '{section.ClientTempId}' columnSpan {span} is not in the discrete options.");
                    executable = false;
                }
            }

            if (section.RowSpan is int row and > 0)
            {
                if (registration.RowMinSpan is int min && row < min)
                {
                    errors.Add($"Section '{section.ClientTempId}' rowSpan is below the configured minimum.");
                    executable = false;
                }

                if (registration.RowMaxSpan is int max && row > max)
                {
                    errors.Add($"Section '{section.ClientTempId}' rowSpan exceeds the configured maximum.");
                    executable = false;
                }
            }

            Guid? requiredSettings = registration.SettingsElementTypeKey;
            if (requiredSettings is Guid rs && rs != Guid.Empty)
            {
                if (section.SettingsElementTypeKey != rs)
                {
                    errors.Add($"Section '{section.ClientTempId}' settings element identity does not match the registration.");
                    executable = false;
                }
            }
            else if (section.SettingsElementTypeKey is Guid unexpected && unexpected != Guid.Empty)
            {
                errors.Add($"Section '{section.ClientTempId}' declares unexpected settings element identity.");
                executable = false;
            }

            // Server-derived mandatory / readiness requirements. Ignore AI claims that they are resolved.
            foreach (string action in component.Readiness.RequiredEditorActions)
            {
                if (!string.IsNullOrWhiteSpace(action))
                    unresolved.Add($"Section '{component.Name}': {action.Trim()}");
            }

            foreach (ComponentPropertyIntelligence property in component.Properties.Where(p => p.Mandatory))
            {
                unresolved.Add(
                    $"Section '{component.Name}' requires mandatory property '{property.Alias}' ({property.GenerationClass}).");
            }

            if (requiredSettings is Guid settingsKey
                && settingsKey != Guid.Empty
                && registration.Readiness?.Settings is not (GenerationReadiness.Ready or GenerationReadiness.NotApplicable))
            {
                unresolved.Add(
                    $"Section '{component.Name}' requires settings element {settingsKey:D} content before composition.");
            }

            if (component.Readiness.BlocksAutomaticComposition
                || component.GenerationReadiness == GenerationReadiness.NotReady
                || registration.Readiness?.BlocksAutomaticComposition == true)
            {
                executable = false;
                unresolved.Add($"Section '{component.Name}' blocks automatic composition until requirements are resolved.");
            }

            validatedSections.Add(section with
            {
                ContentElementTypeName = component.Name,
                ContentElementTypeAlias = component.Alias,
                TargetPropertyTypeKey = composition.PropertyTypeKey,
                TargetDataTypeKey = composition.DataTypeKey,
                PlacementKind = placement,
                // Strip provider-asserted unresolved lists; server owns them.
                UnresolvedRequirements = [],
                RequiredSettings = requiredSettings is Guid sk && sk != Guid.Empty
                    ? [sk.ToString("D")]
                    : [],
                RequiredReferences = component.Properties
                    .Where(p => p.Mandatory
                                && p.GenerationClass == PropertyGenerationClass.ReferenceSelectionRequired)
                    .Select(p => p.Alias)
                    .Distinct(StringComparer.Ordinal)
                    .ToArray(),
            });
        }

        ValidateGraph(validatedSections, scoped, errors, ref executable);
        ValidateEditorAndAreaLimits(validatedSections, scoped, errors, ref executable);
        ValidateTargetedPropertyMinimums(validatedSections, request, scoped, errors, ref executable);

        unresolved = unresolved
            .Where(u => !string.IsNullOrWhiteSpace(u))
            .Distinct(StringComparer.Ordinal)
            .ToList();

        if (PagePlanComponentSelection.Notice(
                PagePlanComponentSelection.Select(scoped, request, PagePlanPlanningCatalogue.MaxComponents)) is { } notice)
        {
            warnings.Add(notice);
        }

        bool requiresInput = unresolved.Count > 0;
        if (requiresInput)
            executable = false;

        string lifecycle = errors.Count > 0
            ? PagePlanLifecycleStates.Invalid
            : requiresInput
                ? PagePlanLifecycleStates.RequiresInput
                : plan.LifecycleState is PagePlanLifecycleStates.Approved
                    ? PagePlanLifecycleStates.Approved
                    : PagePlanLifecycleStates.ReadyForReview;

        if (errors.Count > 0)
            executable = false;

        var normalized = new PagePlanDocument
        {
            LifecycleState = lifecycle,
            SchemaFingerprint = scoped.SchemaFingerprint,
            SiteRootKey = request.SiteRootKey,
            Culture = string.IsNullOrWhiteSpace(request.Culture) ? scoped.Culture : request.Culture.Trim(),
            IntentKind = request.IntentKind,
            PageName = plan.PageName,
            PageObjective = plan.PageObjective,
            TargetAudience = plan.TargetAudience,
            SeoIntent = plan.SeoIntent,
            TargetDocumentTypeKey = request.TargetDocumentTypeKey,
            TargetPropertyTypeKey = request.TargetPropertyTypeKey ?? plan.TargetPropertyTypeKey,
            TargetDataTypeKey = validatedSections.FirstOrDefault()?.TargetDataTypeKey,
            ParentDocumentKey = request.ParentDocumentKey,
            ExistingDocumentKey = request.ExistingDocumentKey,
            ReferenceDocumentKey = request.ReferenceDocumentKey,
            ExecutableComposition = executable && !requiresInput && errors.Count == 0,
            Sections = validatedSections,
            ValidationWarnings = warnings.Distinct(StringComparer.Ordinal).ToArray(),
            UnresolvedRequirements = unresolved,
        };

        bool retryable = errors.Count > 0
            && errors.All(e =>
                !e.Contains("fingerprint", StringComparison.OrdinalIgnoreCase)
                && !e.Contains("no Block Grid/List composition", StringComparison.OrdinalIgnoreCase)
                && !e.Contains("deferred", StringComparison.OrdinalIgnoreCase));

        return new PagePlanValidationResult
        {
            Accepted = errors.Count == 0,
            Plan = normalized,
            Errors = errors,
            ExecutableComposition = normalized.ExecutableComposition,
            Retryable = retryable,
        };
    }

    private static void ValidateGraph(
        IReadOnlyList<PagePlanSection> sections,
        ScopedComponentIntelligenceCatalogue scoped,
        List<string> errors,
        ref bool executable)
    {
        var byId = sections.ToDictionary(s => s.ClientTempId, StringComparer.Ordinal);

        foreach (PagePlanSection section in sections)
        {
            if (!string.Equals(section.PlacementKind, "area", StringComparison.Ordinal))
                continue;

            if (string.IsNullOrWhiteSpace(section.ParentClientTempId)
                || !byId.TryGetValue(section.ParentClientTempId, out PagePlanSection? parent))
            {
                errors.Add($"Section '{section.ClientTempId}' parentClientTempId does not reference an existing section.");
                executable = false;
                continue;
            }

            if (DetectCycle(section.ClientTempId, byId, out string cyclePath))
            {
                errors.Add($"Section '{section.ClientTempId}' participates in a circular parent relationship ({cyclePath}).");
                executable = false;
                continue;
            }

            int depth = MeasureDepth(section.ClientTempId, byId);
            if (depth > MaxDepth)
            {
                errors.Add($"Section '{section.ClientTempId}' exceeds maximum nesting depth ({MaxDepth}).");
                executable = false;
            }

            if (section.AreaKey is not Guid areaKey || areaKey == Guid.Empty)
                continue;

            DocumentCompositionProperty? parentComposition = scoped.CompositionProperties
                .FirstOrDefault(c => c.PropertyTypeKey == parent.TargetPropertyTypeKey);
            BlockEditorIntelligence? parentEditor = scoped.BlockEditors
                .FirstOrDefault(e => e.DataTypeKey == (parent.TargetDataTypeKey ?? parentComposition?.DataTypeKey));
            BlockTypeIntelligence? parentRegistration = parentEditor?.Blocks
                .FirstOrDefault(b => b.ContentElementTypeKey == parent.ContentElementTypeKey);
            BlockAreaCapability? area = parentRegistration?.Areas.FirstOrDefault(a => a.Key == areaKey);
            if (area is null)
            {
                errors.Add(
                    $"Section '{section.ClientTempId}' areaKey is not owned by parent '{parent.ClientTempId}'.");
                executable = false;
                continue;
            }

            if (string.Equals(area.AllowanceKind, AreaAllowanceKind.Unknown, StringComparison.OrdinalIgnoreCase)
                || string.IsNullOrWhiteSpace(area.AllowanceKind))
            {
                errors.Add($"Section '{section.ClientTempId}' targets an area with unknown allowance constraints.");
                executable = false;
            }
            else if (string.Equals(area.AllowanceKind, AreaAllowanceKind.Restricted, StringComparison.OrdinalIgnoreCase)
                     && !area.AllowedElementTypeKeys.Contains(section.ContentElementTypeKey))
            {
                errors.Add($"Section '{section.ClientTempId}' is not in the restricted area allowance.");
                executable = false;
            }

            BlockAreaElementAllowance? elementAllowance = area.ElementAllowances
                .FirstOrDefault(a => a.ElementTypeKey == section.ContentElementTypeKey);
            if (elementAllowance is not null)
            {
                int siblings = sections.Count(s =>
                    string.Equals(s.ParentClientTempId, section.ParentClientTempId, StringComparison.Ordinal)
                    && s.AreaKey == areaKey
                    && s.ContentElementTypeKey == section.ContentElementTypeKey);
                if (elementAllowance.MaxAllowed is int maxAllowed && siblings > maxAllowed)
                {
                    errors.Add(
                        $"Area '{area.Alias}' exceeds per-element allowance max ({maxAllowed}) for '{section.ContentElementTypeAlias}'.");
                    executable = false;
                }
            }
        }
    }

    /// <summary>
    /// Required composition properties (explicit target or sole scoped property) must satisfy
    /// MinBlocks even when the plan has zero root sections for that property.
    /// Unknown placement / settings requirements already mark ExecutableComposition=false above.
    /// </summary>
    private static void ValidateTargetedPropertyMinimums(
        IReadOnlyList<PagePlanSection> sections,
        PagePlanSubmitRequest request,
        ScopedComponentIntelligenceCatalogue scoped,
        List<string> errors,
        ref bool executable)
    {
        IEnumerable<DocumentCompositionProperty> targets = request.TargetPropertyTypeKey is Guid targetProp
            && targetProp != Guid.Empty
            ? scoped.CompositionProperties.Where(p => p.PropertyTypeKey == targetProp)
            : scoped.CompositionProperties;

        foreach (DocumentCompositionProperty composition in targets)
        {
            BlockEditorIntelligence? editor = scoped.BlockEditors
                .FirstOrDefault(e => e.DataTypeKey == composition.DataTypeKey);
            if (editor?.MinBlocks is not int min || min <= 0)
                continue;

            int rootCount = sections.Count(s =>
                string.Equals(s.PlacementKind, "root", StringComparison.Ordinal)
                && s.TargetPropertyTypeKey == composition.PropertyTypeKey
                && s.TargetDataTypeKey == composition.DataTypeKey);

            if (rootCount < min)
            {
                errors.Add(
                    $"Targeted property '{composition.PropertyAlias}' requires at least {min} root section(s); plan has {rootCount}.");
                executable = false;
            }
        }
    }

    private static void ValidateEditorAndAreaLimits(
        IReadOnlyList<PagePlanSection> sections,
        ScopedComponentIntelligenceCatalogue scoped,
        List<string> errors,
        ref bool executable)
    {
        // Group root sections by (TargetPropertyTypeKey, TargetDataTypeKey) — two properties sharing
        // the same Data Type have independent block limits.
        foreach (var group in sections
                     .Where(s => string.Equals(s.PlacementKind, "root", StringComparison.Ordinal))
                     .GroupBy(s => (s.TargetPropertyTypeKey, s.TargetDataTypeKey)))
        {
            if (group.Key.TargetDataTypeKey is not Guid dataTypeKey)
                continue;

            BlockEditorIntelligence? editor = scoped.BlockEditors.FirstOrDefault(e => e.DataTypeKey == dataTypeKey);
            if (editor is null)
                continue;

            int count = group.Count();
            if (editor.MinBlocks is int min && count < min)
            {
                errors.Add($"Plan has {count} root block(s) for Data Type {dataTypeKey:D}; minimum is {min}.");
                executable = false;
            }

            if (editor.MaxBlocks is int max && count > max)
            {
                errors.Add($"Plan has {count} root block(s) for Data Type {dataTypeKey:D}; maximum is {max}.");
                executable = false;
            }

            if (editor.UseSingleBlockMode == true && count > 1)
            {
                errors.Add($"Block List single-block mode allows only one root block for Data Type {dataTypeKey:D}.");
                executable = false;
            }
        }

        // Area min/max across the plan graph.
        var byId = sections.ToDictionary(s => s.ClientTempId, StringComparer.Ordinal);

        // Collect all areas that exist on parent sections in the plan, so we can
        // validate min counts even for areas with zero children.
        var allParentAreas = new HashSet<(string ParentId, Guid AreaKey)>();
        foreach (PagePlanSection parentSection in sections)
        {
            DocumentCompositionProperty? parentComp = scoped.CompositionProperties
                .FirstOrDefault(c => c.PropertyTypeKey == parentSection.TargetPropertyTypeKey);
            BlockEditorIntelligence? parentEditor = scoped.BlockEditors
                .FirstOrDefault(e => e.DataTypeKey == (parentSection.TargetDataTypeKey ?? parentComp?.DataTypeKey));
            BlockTypeIntelligence? parentReg = parentEditor?.Blocks
                .FirstOrDefault(b => b.ContentElementTypeKey == parentSection.ContentElementTypeKey);
            if (parentReg is null)
                continue;
            foreach (BlockAreaCapability a in parentReg.Areas)
                allParentAreas.Add((parentSection.ClientTempId, a.Key));
        }

        var areaChildCounts = new Dictionary<(string ParentId, Guid AreaKey), int>();
        foreach (PagePlanSection s in sections)
        {
            if (!string.Equals(s.PlacementKind, "area", StringComparison.Ordinal)
                || s.AreaKey is null
                || string.IsNullOrWhiteSpace(s.ParentClientTempId))
                continue;

            // Reject cross-property parent/child: child's TargetPropertyTypeKey must match parent's.
            if (byId.TryGetValue(s.ParentClientTempId, out PagePlanSection? parentSec)
                && s.TargetPropertyTypeKey is Guid childProp
                && parentSec.TargetPropertyTypeKey is Guid parentProp
                && childProp != parentProp)
            {
                errors.Add($"Section '{s.ClientTempId}' TargetPropertyTypeKey differs from parent '{s.ParentClientTempId}' (cross-property nesting is not allowed).");
                executable = false;
            }

            var key = (s.ParentClientTempId, s.AreaKey.Value);
            areaChildCounts[key] = areaChildCounts.GetValueOrDefault(key) + 1;
        }

        // Validate all parent areas, including those with zero children.
        foreach ((string parentId, Guid areaKey) in allParentAreas)
        {
            if (!byId.TryGetValue(parentId, out PagePlanSection? parent))
                continue;

            BlockEditorIntelligence? editor = scoped.BlockEditors
                .FirstOrDefault(e => e.DataTypeKey == parent.TargetDataTypeKey);
            BlockAreaCapability? area = editor?.Blocks
                .FirstOrDefault(b => b.ContentElementTypeKey == parent.ContentElementTypeKey)
                ?.Areas.FirstOrDefault(a => a.Key == areaKey);
            if (area is null)
                continue;

            int count = areaChildCounts.GetValueOrDefault((parentId, areaKey));

            if (area.Min is int amin && count < amin)
            {
                errors.Add($"Area '{area.Alias}' on section '{parentId}' has {count} child block(s); minimum is {amin}.");
                executable = false;
            }

            if (area.Max is int amax && count > amax)
            {
                errors.Add($"Area '{area.Alias}' on section '{parentId}' has {count} child block(s); maximum is {amax}.");
                executable = false;
            }

            // Per-element minimum allowances.
            foreach (BlockAreaElementAllowance elementAllowance in area.ElementAllowances)
            {
                if (elementAllowance.MinAllowed is not int minReq || minReq <= 0)
                    continue;
                int elementCount = sections.Count(s =>
                    string.Equals(s.ParentClientTempId, parentId, StringComparison.Ordinal)
                    && s.AreaKey == areaKey
                    && s.ContentElementTypeKey == elementAllowance.ElementTypeKey);
                if (elementCount < minReq)
                {
                    errors.Add($"Area '{area.Alias}' on section '{parentId}' requires at least {minReq} of element {elementAllowance.ElementTypeKey:D}; plan has {elementCount}.");
                    executable = false;
                }
            }
        }
    }

    private static bool DetectCycle(
        string startId,
        IReadOnlyDictionary<string, PagePlanSection> byId,
        out string path)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var chain = new List<string>();
        string? current = startId;
        while (!string.IsNullOrWhiteSpace(current))
        {
            if (!seen.Add(current))
            {
                path = string.Join(" -> ", chain.Append(current));
                return true;
            }

            chain.Add(current);
            if (!byId.TryGetValue(current, out PagePlanSection? section)
                || string.IsNullOrWhiteSpace(section.ParentClientTempId))
            {
                break;
            }

            current = section.ParentClientTempId;
        }

        path = string.Empty;
        return false;
    }

    private static int MeasureDepth(string startId, IReadOnlyDictionary<string, PagePlanSection> byId)
    {
        int depth = 0;
        string? current = startId;
        var seen = new HashSet<string>(StringComparer.Ordinal);
        while (!string.IsNullOrWhiteSpace(current) && seen.Add(current))
        {
            if (!byId.TryGetValue(current, out PagePlanSection? section)
                || string.IsNullOrWhiteSpace(section.ParentClientTempId))
            {
                break;
            }

            depth++;
            current = section.ParentClientTempId;
        }

        return depth;
    }

    private static DocumentCompositionProperty? ResolveComposition(
        PagePlanSection section,
        PagePlanSubmitRequest request,
        ScopedComponentIntelligenceCatalogue scoped,
        List<string> errors)
    {
        IEnumerable<DocumentCompositionProperty> candidates = scoped.CompositionProperties;

        if (request.TargetPropertyTypeKey is Guid requestProp && requestProp != Guid.Empty)
            candidates = candidates.Where(c => c.PropertyTypeKey == requestProp);

        if (section.TargetPropertyTypeKey is Guid sectionProp && sectionProp != Guid.Empty)
        {
            candidates = candidates.Where(c => c.PropertyTypeKey == sectionProp);
            if (!candidates.Any())
            {
                errors.Add(
                    $"Section '{section.ClientTempId}' targetPropertyTypeKey does not match an authorized composition property.");
                return null;
            }
        }

        if (section.TargetDataTypeKey is Guid dt && dt != Guid.Empty)
        {
            candidates = candidates.Where(c => c.DataTypeKey == dt);
            if (!candidates.Any())
            {
                errors.Add(
                    $"Section '{section.ClientTempId}' targetDataTypeKey does not match the selected composition property.");
                return null;
            }
        }

        DocumentCompositionProperty[] matches = candidates
            .Where(c => c.AllowedBlockContentTypeKeys.Contains(section.ContentElementTypeKey))
            .ToArray();

        if (matches.Length == 0)
        {
            errors.Add(
                $"Section '{section.ClientTempId}' has an invalid property/Data Type combination for the component.");
            return null;
        }

        // Multiple properties may share one Data Type — require an explicit property identity when ambiguous.
        if (matches.Length > 1
            && section.TargetPropertyTypeKey is null
            && request.TargetPropertyTypeKey is null)
        {
            errors.Add(
                $"Section '{section.ClientTempId}' is ambiguous across multiple composition properties sharing a Data Type; specify targetPropertyTypeKey.");
            return null;
        }

        return matches[0];
    }

    private static PagePlanDocument MapRaw(
        ProviderPagePlanDto raw,
        PagePlanSubmitRequest request,
        ScopedComponentIntelligenceCatalogue scoped,
        string lifecycleState,
        List<string> mapErrors)
    {
        var sections = new List<PagePlanSection>();
        int order = 0;
        foreach (ProviderSectionDto s in raw.Sections ?? [])
        {
            GuidParseResult contentKey = ParseGuidRequired(s.ContentElementTypeKey, "contentElementTypeKey", mapErrors, s.ClientTempId);
            GuidParseResult propertyKey = ParseGuidOptional(s.TargetPropertyTypeKey, "targetPropertyTypeKey", mapErrors, s.ClientTempId);
            GuidParseResult dataTypeKey = ParseGuidOptional(s.TargetDataTypeKey, "targetDataTypeKey", mapErrors, s.ClientTempId);
            GuidParseResult areaKey = ParseGuidOptional(s.AreaKey, "areaKey", mapErrors, s.ClientTempId);
            GuidParseResult settingsKey = ParseGuidOptional(s.SettingsElementTypeKey, "settingsElementTypeKey", mapErrors, s.ClientTempId);

            sections.Add(new PagePlanSection
            {
                ClientTempId = s.ClientTempId?.Trim() ?? string.Empty,
                SortOrder = s.SortOrder >= 0 ? s.SortOrder : order,
                Purpose = s.Purpose?.Trim() ?? string.Empty,
                ContentElementTypeKey = contentKey.Value ?? Guid.Empty,
                TargetPropertyTypeKey = propertyKey.Value,
                TargetDataTypeKey = dataTypeKey.Value,
                PlacementKind = string.IsNullOrWhiteSpace(s.PlacementKind) ? "root" : s.PlacementKind.Trim(),
                AreaKey = areaKey.Value,
                ParentClientTempId = string.IsNullOrWhiteSpace(s.ParentClientTempId) ? null : s.ParentClientTempId.Trim(),
                ColumnSpan = s.ColumnSpan is > 0 ? s.ColumnSpan : null,
                RowSpan = s.RowSpan is > 0 ? s.RowSpan : null,
                SettingsElementTypeKey = settingsKey.Value,
                Action = string.IsNullOrWhiteSpace(s.Action) ? PagePlanSectionActions.ProposeNew : s.Action.Trim(),
                SelectionRationale = s.SelectionRationale?.Trim() ?? string.Empty,
                RequiredSettings = s.RequiredSettings ?? [],
                RequiredReferences = s.RequiredReferences ?? [],
                UnresolvedRequirements = [],
            });
            order++;
        }

        return new PagePlanDocument
        {
            LifecycleState = lifecycleState,
            SchemaFingerprint = scoped.SchemaFingerprint,
            SiteRootKey = request.SiteRootKey,
            Culture = request.Culture?.Trim() ?? scoped.Culture,
            IntentKind = request.IntentKind,
            PageName = request.PageName?.Trim() ?? string.Empty,
            PageObjective = raw.PageObjective?.Trim() ?? request.PageObjective?.Trim() ?? string.Empty,
            TargetAudience = request.TargetAudience?.Trim() ?? string.Empty,
            SeoIntent = raw.SeoIntent?.Trim() ?? string.Empty,
            TargetDocumentTypeKey = request.TargetDocumentTypeKey,
            TargetPropertyTypeKey = request.TargetPropertyTypeKey,
            ParentDocumentKey = request.ParentDocumentKey,
            ExistingDocumentKey = request.ExistingDocumentKey,
            ReferenceDocumentKey = request.ReferenceDocumentKey,
            ExecutableComposition = false,
            Sections = sections,
            ValidationWarnings = [],
            UnresolvedRequirements = [],
        };
    }

    private readonly record struct GuidParseResult(Guid? Value, bool Malformed);

    private static GuidParseResult ParseGuidRequired(
        string? value,
        string field,
        List<string> errors,
        string? clientTempId)
    {
        GuidParseResult parsed = ParseGuidOptional(value, field, errors, clientTempId);
        if (parsed.Value is null && !parsed.Malformed)
        {
            errors.Add($"Section '{clientTempId}' {field} is required.");
        }

        return parsed;
    }

    private static GuidParseResult ParseGuidOptional(
        string? value,
        string field,
        List<string> errors,
        string? clientTempId)
    {
        if (string.IsNullOrWhiteSpace(value))
            return new GuidParseResult(null, false);

        if (!Guid.TryParse(value.Trim(), out Guid g) || g == Guid.Empty)
        {
            errors.Add($"Section '{clientTempId}' {field} is a malformed identifier.");
            return new GuidParseResult(null, true);
        }

        return new GuidParseResult(g, false);
    }

    private static PagePlanValidationResult Reject(IReadOnlyList<string> errors, bool retryable) =>
        new()
        {
            Accepted = false,
            Plan = null,
            Errors = errors,
            ExecutableComposition = false,
            Retryable = retryable,
        };

    private sealed class ProviderPagePlanDto
    {
        public string? PageObjective { get; set; }
        public string? SeoIntent { get; set; }
        public List<ProviderSectionDto>? Sections { get; set; }
        public List<string>? UnresolvedRequirements { get; set; }
    }

    private sealed class ProviderSectionDto
    {
        public string? ClientTempId { get; set; }
        public int SortOrder { get; set; }
        public string? Purpose { get; set; }
        public string? ContentElementTypeKey { get; set; }
        public string? TargetPropertyTypeKey { get; set; }
        public string? TargetDataTypeKey { get; set; }
        public string? PlacementKind { get; set; }
        public string? AreaKey { get; set; }
        public string? ParentClientTempId { get; set; }
        public int ColumnSpan { get; set; }
        public int RowSpan { get; set; }
        public string? SettingsElementTypeKey { get; set; }
        public string? Action { get; set; }
        public string? SelectionRationale { get; set; }
        public List<string>? RequiredSettings { get; set; }
        public List<string>? RequiredReferences { get; set; }
        public List<string>? UnresolvedRequirements { get; set; }
    }
}
