using System.Text.Json;
using UMBFY.Umbraco.ContentStudio.ComponentIntelligence;
using UMBFY.Umbraco.ContentStudio.Discovery.Models;

namespace UMBFY.Umbraco.ContentStudio.PagePlanning;

/// <summary>
/// Deterministic validation of AI (or manually edited) page plans against scoped Component Intelligence.
/// Unknown / invalid configurations are never silently accepted.
/// </summary>
public static class PagePlanValidator
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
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

        return ValidateDocument(MapRaw(raw, request, scoped, lifecycleState), request, scoped);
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
        var unresolved = new List<string>(plan.UnresolvedRequirements ?? []);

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

        var tempIds = new HashSet<string>(StringComparer.Ordinal);
        var validatedSections = new List<PagePlanSection>();
        bool executable = true;

        foreach (PagePlanSection section in plan.Sections.OrderBy(s => s.SortOrder))
        {
            if (string.IsNullOrWhiteSpace(section.ClientTempId) || !tempIds.Add(section.ClientTempId))
            {
                errors.Add("Section clientTempId is missing or duplicated.");
                executable = false;
                continue;
            }

            ComponentIntelligenceEntry? component = scoped.AllowedComponents
                .FirstOrDefault(c => c.Key == section.ContentElementTypeKey);
            if (component is null)
            {
                errors.Add($"Section '{section.ClientTempId}' references a component that is not allowed in scope.");
                executable = false;
                continue;
            }

            DocumentCompositionProperty? composition = ResolveComposition(section, request, scoped);
            if (composition is null)
            {
                errors.Add($"Section '{section.ClientTempId}' has an invalid property/Data Type combination.");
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

            if (string.Equals(section.PlacementKind, "root", StringComparison.Ordinal))
            {
                if (registration.AllowAtRoot == false)
                {
                    errors.Add($"Section '{section.ClientTempId}' is not allowed at root for this registration.");
                    executable = false;
                }
            }
            else if (string.Equals(section.PlacementKind, "area", StringComparison.Ordinal))
            {
                if (section.AreaKey is null || section.AreaKey == Guid.Empty)
                {
                    errors.Add($"Section '{section.ClientTempId}' area placement requires an areaKey.");
                    executable = false;
                }
                else
                {
                    BlockAreaCapability? area = FindArea(editor, section.AreaKey.Value);
                    if (area is null)
                    {
                        errors.Add($"Section '{section.ClientTempId}' references an unknown area key.");
                        executable = false;
                    }
                    else if (string.Equals(area.AllowanceKind, AreaAllowanceKind.Unknown, StringComparison.OrdinalIgnoreCase))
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
                }
            }
            else
            {
                errors.Add($"Section '{section.ClientTempId}' has an unsupported placementKind.");
                executable = false;
            }

            if (section.ColumnSpan is int span and > 0)
            {
                if (registration.ColumnSpanOptions.Count > 0
                    && !registration.ColumnSpanOptions.Contains(span))
                {
                    errors.Add($"Section '{section.ClientTempId}' columnSpan {span} is not in the discrete options.");
                    executable = false;
                }
                else if (registration.ColumnSpanOptions.Count == 0 && registration.ColumnSpanOptionsUnknown)
                {
                    errors.Add($"Section '{section.ClientTempId}' cannot assert a columnSpan against unknown options.");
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

            if (registration.SettingsElementTypeKey is Guid requiredSettings
                && requiredSettings != Guid.Empty
                && section.SettingsElementTypeKey != requiredSettings)
            {
                errors.Add($"Section '{section.ClientTempId}' settings element identity does not match the registration.");
                executable = false;
            }

            if (component.Readiness.BlocksAutomaticComposition
                || component.GenerationReadiness == GenerationReadiness.NotReady
                || registration.Readiness?.BlocksAutomaticComposition == true)
            {
                executable = false;
                unresolved.Add($"Section '{component.Name}' blocks automatic composition until requirements are resolved.");
            }

            if (section.UnresolvedRequirements.Count > 0)
                unresolved.AddRange(section.UnresolvedRequirements);

            validatedSections.Add(section with
            {
                ContentElementTypeName = component.Name,
                ContentElementTypeAlias = component.Alias,
                TargetPropertyTypeKey = composition.PropertyTypeKey,
                TargetDataTypeKey = composition.DataTypeKey,
            });
        }

        if (editorMinMaxViolated(scoped, validatedSections, out string? minMaxError))
        {
            errors.Add(minMaxError!);
            executable = false;
        }

        bool requiresInput = unresolved.Count > 0;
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
            UnresolvedRequirements = unresolved.Distinct(StringComparer.Ordinal).ToArray(),
        };

        // Content/placement errors are correctable via bounded AI retries.
        // Fingerprint / empty-catalogue structural failures are not AI-correctable.
        bool retryable = errors.Count > 0
            && errors.All(e =>
                !e.Contains("fingerprint", StringComparison.OrdinalIgnoreCase)
                && !e.Contains("no Block Grid/List composition", StringComparison.OrdinalIgnoreCase));

        return new PagePlanValidationResult
        {
            Accepted = errors.Count == 0,
            Plan = normalized,
            Errors = errors,
            ExecutableComposition = normalized.ExecutableComposition,
            Retryable = retryable,
        };
    }

    private static DocumentCompositionProperty? ResolveComposition(
        PagePlanSection section,
        PagePlanSubmitRequest request,
        ScopedComponentIntelligenceCatalogue scoped)
    {
        IEnumerable<DocumentCompositionProperty> candidates = scoped.CompositionProperties;
        if (request.TargetPropertyTypeKey is Guid prop && prop != Guid.Empty)
            candidates = candidates.Where(c => c.PropertyTypeKey == prop);
        else if (section.TargetPropertyTypeKey is Guid sectionProp && sectionProp != Guid.Empty)
            candidates = candidates.Where(c => c.PropertyTypeKey == sectionProp);

        if (section.TargetDataTypeKey is Guid dt && dt != Guid.Empty)
            candidates = candidates.Where(c => c.DataTypeKey == dt);

        return candidates.FirstOrDefault(c => c.AllowedBlockContentTypeKeys.Contains(section.ContentElementTypeKey))
            ?? candidates.FirstOrDefault();
    }

    private static BlockAreaCapability? FindArea(BlockEditorIntelligence editor, Guid areaKey)
    {
        foreach (BlockTypeIntelligence block in editor.Blocks)
        {
            BlockAreaCapability? area = block.Areas.FirstOrDefault(a => a.Key == areaKey);
            if (area is not null)
                return area;
        }

        return null;
    }

    private static bool editorMinMaxViolated(
        ScopedComponentIntelligenceCatalogue scoped,
        IReadOnlyList<PagePlanSection> sections,
        out string? error)
    {
        error = null;
        foreach (IGrouping<Guid?, PagePlanSection> group in sections.GroupBy(s => s.TargetDataTypeKey))
        {
            if (group.Key is not Guid dataTypeKey)
                continue;
            BlockEditorIntelligence? editor = scoped.BlockEditors.FirstOrDefault(e => e.DataTypeKey == dataTypeKey);
            if (editor is null)
                continue;
            int count = group.Count();
            if (editor.MinBlocks is int min && count < min)
            {
                error = $"Plan has {count} block(s) for Data Type {dataTypeKey:D}; minimum is {min}.";
                return true;
            }

            if (editor.MaxBlocks is int max && count > max)
            {
                error = $"Plan has {count} block(s) for Data Type {dataTypeKey:D}; maximum is {max}.";
                return true;
            }
        }

        return false;
    }

    private static PagePlanDocument MapRaw(
        ProviderPagePlanDto raw,
        PagePlanSubmitRequest request,
        ScopedComponentIntelligenceCatalogue scoped,
        string lifecycleState)
    {
        var sections = new List<PagePlanSection>();
        int order = 0;
        foreach (ProviderSectionDto s in raw.Sections ?? [])
        {
            sections.Add(new PagePlanSection
            {
                ClientTempId = s.ClientTempId?.Trim() ?? string.Empty,
                SortOrder = s.SortOrder >= 0 ? s.SortOrder : order,
                Purpose = s.Purpose?.Trim() ?? string.Empty,
                ContentElementTypeKey = ParseGuid(s.ContentElementTypeKey) ?? Guid.Empty,
                TargetPropertyTypeKey = ParseGuid(s.TargetPropertyTypeKey),
                TargetDataTypeKey = ParseGuid(s.TargetDataTypeKey),
                PlacementKind = string.IsNullOrWhiteSpace(s.PlacementKind) ? "root" : s.PlacementKind.Trim(),
                AreaKey = ParseGuid(s.AreaKey),
                ParentClientTempId = string.IsNullOrWhiteSpace(s.ParentClientTempId) ? null : s.ParentClientTempId.Trim(),
                ColumnSpan = s.ColumnSpan is > 0 ? s.ColumnSpan : null,
                RowSpan = s.RowSpan is > 0 ? s.RowSpan : null,
                SettingsElementTypeKey = ParseGuid(s.SettingsElementTypeKey),
                Action = string.IsNullOrWhiteSpace(s.Action) ? PagePlanSectionActions.ProposeNew : s.Action.Trim(),
                SelectionRationale = s.SelectionRationale?.Trim() ?? string.Empty,
                RequiredSettings = s.RequiredSettings ?? [],
                RequiredReferences = s.RequiredReferences ?? [],
                UnresolvedRequirements = s.UnresolvedRequirements ?? [],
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
            UnresolvedRequirements = raw.UnresolvedRequirements ?? [],
        };
    }

    private static Guid? ParseGuid(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return null;
        return Guid.TryParse(value.Trim(), out Guid g) && g != Guid.Empty ? g : null;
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
