using UMBFY.Umbraco.PropertyRules.Serialization;

namespace UMBFY.Umbraco.PropertyRules.Api.Models;

/// <summary>A rule as the backoffice sees it.</summary>
public sealed class PropertyRuleResponseModel
{
    /// <summary>Rule id.</summary>
    public Guid Id { get; set; }

    /// <summary>Content type key.</summary>
    public Guid ContentTypeKey { get; set; }

    /// <summary>Content type alias.</summary>
    public string ContentTypeAlias { get; set; } = string.Empty;

    /// <summary>Rule name.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Rule description.</summary>
    public string? Description { get; set; }

    /// <summary>Whether the rule is evaluated.</summary>
    public bool Enabled { get; set; }

    /// <summary>Evaluation order; lower runs first.</summary>
    public int Priority { get; set; }

    /// <summary>Specification schema version.</summary>
    public int SchemaVersion { get; set; }

    /// <summary>Condition tree and targets.</summary>
    public RuleSpecificationDocument Specification { get; set; } = new();

    /// <summary>Creation timestamp.</summary>
    public DateTimeOffset CreatedUtc { get; set; }

    /// <summary>Last update timestamp.</summary>
    public DateTimeOffset UpdatedUtc { get; set; }

    /// <summary>
    /// Concurrency token. Must be echoed back on update; a stale value is rejected rather
    /// than overwriting a concurrent edit.
    /// </summary>
    public int Version { get; set; }

    /// <summary>A one-line, human-readable summary of the condition, for the rule list.</summary>
    public string ConditionSummary { get; set; } = string.Empty;

    /// <summary>Target property aliases, for the rule list.</summary>
    public IReadOnlyList<string> TargetAliases { get; set; } = Array.Empty<string>();
}

/// <summary>Request body for creating or updating a rule.</summary>
public sealed class PropertyRuleWriteModel
{
    /// <summary>
    /// Rule id. Required on update; optional on create, where the server assigns one when
    /// omitted.
    /// </summary>
    public Guid? Id { get; set; }

    /// <summary>Content type key the rule belongs to.</summary>
    public Guid ContentTypeKey { get; set; }

    /// <summary>Rule name.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Rule description.</summary>
    public string? Description { get; set; }

    /// <summary>Whether the rule is evaluated.</summary>
    public bool Enabled { get; set; } = true;

    /// <summary>Evaluation order; lower runs first.</summary>
    public int Priority { get; set; }

    /// <summary>Condition tree and targets.</summary>
    public RuleSpecificationDocument Specification { get; set; } = new();

    /// <summary>Concurrency token read with the rule. Required on update.</summary>
    public int Version { get; set; }
}

/// <summary>A paged list of rules.</summary>
public sealed class PropertyRuleListResponseModel
{
    /// <summary>The rules on this page.</summary>
    public IReadOnlyList<PropertyRuleResponseModel> Items { get; set; } =
        Array.Empty<PropertyRuleResponseModel>();

    /// <summary>Total matching rules, ignoring paging.</summary>
    public int Total { get; set; }
}

/// <summary>
/// The runtime's view of one content type: its enabled rules plus the property editor of
/// each property a rule can target.
/// <para>
/// The editor alias is included because the backoffice's own
/// <c>UmbPropertyTypeModel</c> carries only <c>dataType.unique</c>, not the editor's schema
/// alias, so the client cannot work out on its own that a property is a Multi URL Picker
/// and that <c>"[]"</c> therefore means empty. Without it the client and the server would
/// disagree about emptiness, which is exactly what the shared emptiness contract exists to
/// prevent.
/// </para>
/// </summary>
public sealed class RuntimeRuleSetResponseModel
{
    /// <summary>The enabled rules for the content type.</summary>
    public IReadOnlyList<PropertyRuleResponseModel> Items { get; set; } =
        Array.Empty<PropertyRuleResponseModel>();

    /// <summary>Number of rules returned.</summary>
    public int Total { get; set; }

    /// <summary>The content type's properties, for emptiness semantics.</summary>
    public IReadOnlyList<RuntimePropertyModel> Properties { get; set; } =
        Array.Empty<RuntimePropertyModel>();
}

/// <summary>A property as the content editor runtime needs to know it.</summary>
public sealed class RuntimePropertyModel
{
    /// <summary>Stable property type key.</summary>
    public Guid PropertyKey { get; set; }

    /// <summary>Property alias.</summary>
    public string Alias { get; set; } = string.Empty;

    /// <summary>Property editor schema alias, e.g. <c>Umbraco.MultiUrlPicker</c>.</summary>
    public string EditorAlias { get; set; } = string.Empty;
}

/// <summary>A diagnostic finding.</summary>
public sealed class RuleDiagnosticModel
{
    /// <summary>Stable diagnostic code.</summary>
    public string Code { get; set; } = string.Empty;

    /// <summary>"info", "warning" or "error".</summary>
    public string Severity { get; set; } = "info";

    /// <summary>Actionable description. Never contains a content value.</summary>
    public string Message { get; set; } = string.Empty;

    /// <summary>The rule the finding is about.</summary>
    public Guid? RuleId { get; set; }

    /// <summary>Name of the rule the finding is about.</summary>
    public string? RuleName { get; set; }

    /// <summary>The content type the finding is about.</summary>
    public Guid? ContentTypeKey { get; set; }

    /// <summary>The property the finding is about.</summary>
    public Guid? PropertyKey { get; set; }

    /// <summary>Alias of the property the finding is about.</summary>
    public string? PropertyAlias { get; set; }
}

/// <summary>A write result, carrying the stored rule and any findings.</summary>
public sealed class PropertyRuleWriteResponseModel
{
    /// <summary>The stored rule, when the write succeeded.</summary>
    public PropertyRuleResponseModel? Rule { get; set; }

    /// <summary>Findings about the rule. Present on success as well as failure.</summary>
    public IReadOnlyList<RuleDiagnosticModel> Diagnostics { get; set; } =
        Array.Empty<RuleDiagnosticModel>();
}

/// <summary>A property definition, for the property picker.</summary>
public sealed class PropertyDefinitionModel
{
    /// <summary>Stable property key. The identity rules are stored against.</summary>
    public Guid Key { get; set; }

    /// <summary>Property alias.</summary>
    public string Alias { get; set; } = string.Empty;

    /// <summary>Property name.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Property description.</summary>
    public string? Description { get; set; }

    /// <summary>Property editor schema alias.</summary>
    public string EditorAlias { get; set; } = string.Empty;

    /// <summary>Property editor UI alias, which the client maps to an icon.</summary>
    public string? EditorUiAlias { get; set; }

    /// <summary>Tab or group name.</summary>
    public string? GroupName { get; set; }

    /// <summary>Sort order within the group.</summary>
    public int SortOrder { get; set; }

    /// <summary>True when the content type marks the property mandatory.</summary>
    public bool IsMandatory { get; set; }

    /// <summary>True when the property varies by culture.</summary>
    public bool VariesByCulture { get; set; }

    /// <summary>True when the property comes from a composition.</summary>
    public bool IsInherited { get; set; }

    /// <summary>Operator wire names applicable to this property's editor.</summary>
    public IReadOnlyList<string> Operators { get; set; } = Array.Empty<string>();
}

/// <summary>A content type and its properties, for the property picker.</summary>
public sealed class ContentTypeSchemaResponseModel
{
    /// <summary>Content type key.</summary>
    public Guid Key { get; set; }

    /// <summary>Content type alias.</summary>
    public string Alias { get; set; } = string.Empty;

    /// <summary>Content type name.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Content type icon.</summary>
    public string? Icon { get; set; }

    /// <summary>True for an Element Type.</summary>
    public bool IsElement { get; set; }

    /// <summary>True when the content type varies by culture.</summary>
    public bool VariesByCulture { get; set; }

    /// <summary>Properties, including inherited ones.</summary>
    public IReadOnlyList<PropertyDefinitionModel> Properties { get; set; } =
        Array.Empty<PropertyDefinitionModel>();
}

/// <summary>A portable export of rules.</summary>
public sealed class RuleExportModel
{
    /// <summary>Export format version.</summary>
    public int FormatVersion { get; set; } = 1;

    /// <summary>When the export was produced.</summary>
    public DateTimeOffset ExportedUtc { get; set; } = DateTimeOffset.UtcNow;

    /// <summary>The exported rules.</summary>
    public IReadOnlyList<ExportedRuleModel> Rules { get; set; } = Array.Empty<ExportedRuleModel>();
}

/// <summary>One rule in an export.</summary>
public sealed class ExportedRuleModel
{
    /// <summary>Rule id, preserved so re-importing updates rather than duplicates.</summary>
    public Guid Id { get; set; }

    /// <summary>Content type key.</summary>
    public Guid ContentTypeKey { get; set; }

    /// <summary>
    /// Content type alias, used to re-resolve the content type when the key does not exist
    /// on the target environment.
    /// </summary>
    public string ContentTypeAlias { get; set; } = string.Empty;

    /// <summary>Rule name.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Rule description.</summary>
    public string? Description { get; set; }

    /// <summary>Whether the rule is evaluated.</summary>
    public bool Enabled { get; set; }

    /// <summary>Evaluation order.</summary>
    public int Priority { get; set; }

    /// <summary>Condition tree and targets.</summary>
    public RuleSpecificationDocument Specification { get; set; } = new();
}

/// <summary>Request body for an import.</summary>
public sealed class RuleImportRequestModel
{
    /// <summary>The payload to import.</summary>
    public RuleExportModel Payload { get; set; } = new();

    /// <summary>
    /// When true, nothing is written and the response reports what would happen. The UI
    /// runs this first so an administrator sees the plan before committing.
    /// </summary>
    public bool DryRun { get; set; } = true;

    /// <summary>
    /// When true, a rule whose content type key is missing is matched by content type alias
    /// instead. Off by default, because alias matching can silently attach rules to the
    /// wrong type after a rename.
    /// </summary>
    public bool AllowAliasFallback { get; set; }

    /// <summary>
    /// When true, an imported rule with an id that already exists overwrites it. Off by
    /// default, so an import never quietly changes a rule an administrator has since edited.
    /// </summary>
    public bool Overwrite { get; set; }

    /// <summary>
    /// When true (the default), the whole payload is validated before anything is written
    /// and a single rejected rule abandons the import. A rule set is a unit: a
    /// half-imported one leaves an administrator unable to tell which rules are new and
    /// which were already there. Set false to apply whatever is valid and report the rest.
    /// </summary>
    public bool Atomic { get; set; } = true;
}

/// <summary>What an import did, or would do.</summary>
public sealed class RuleImportResultModel
{
    /// <summary>True when nothing was written.</summary>
    public bool DryRun { get; set; }

    /// <summary>Rules that would be, or were, created.</summary>
    public IReadOnlyList<RuleImportEntryModel> Created { get; set; } = Array.Empty<RuleImportEntryModel>();

    /// <summary>Rules that would be, or were, updated.</summary>
    public IReadOnlyList<RuleImportEntryModel> Updated { get; set; } = Array.Empty<RuleImportEntryModel>();

    /// <summary>
    /// Rules that are not valid here, each with a reason: an unresolved property, an
    /// ambiguous alias, a duplicate id, a cross-rule conflict. Reported separately from
    /// <see cref="Skipped"/> so a dry run distinguishes "this payload is wrong" from "this
    /// rule is already here".
    /// </summary>
    public IReadOnlyList<RuleImportEntryModel> Invalid { get; set; } = Array.Empty<RuleImportEntryModel>();

    /// <summary>Rules that were skipped, each with a reason.</summary>
    public IReadOnlyList<RuleImportEntryModel> Skipped { get; set; } = Array.Empty<RuleImportEntryModel>();

    /// <summary>
    /// True when the import was abandoned as a batch and nothing was written. Only ever
    /// true for a non-dry-run atomic import that found at least one invalid rule, or whose
    /// transaction did not commit.
    /// </summary>
    public bool RolledBack { get; set; }

    /// <summary>Findings across the imported rules.</summary>
    public IReadOnlyList<RuleDiagnosticModel> Diagnostics { get; set; } = Array.Empty<RuleDiagnosticModel>();
}

/// <summary>One rule's outcome in an import.</summary>
public sealed class RuleImportEntryModel
{
    /// <summary>Rule id in the payload.</summary>
    public Guid Id { get; set; }

    /// <summary>Rule name in the payload.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Content type alias in the payload.</summary>
    public string ContentTypeAlias { get; set; } = string.Empty;

    /// <summary>Why the rule was skipped, when it was.</summary>
    public string? Reason { get; set; }
}
