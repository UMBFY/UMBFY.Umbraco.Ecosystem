using NPoco;
using Umbraco.Cms.Infrastructure.Persistence.DatabaseAnnotations;

namespace UMBFY.Umbraco.PropertyRules.Persistence;

/// <summary>
/// A stored rule. The condition tree and targets live in <see cref="Specification"/> as the
/// JSON wire document, which keeps the schema stable as the rule model grows; the columns
/// hold only what has to be queried or sorted on.
/// </summary>
[TableName(PropertyRulesConstants.RulesTableName)]
[PrimaryKey("id", AutoIncrement = false)]
[ExplicitColumns]
public sealed class PropertyRuleDto
{
    /// <summary>Stable rule id.</summary>
    [Column("id")]
    [PrimaryKeyColumn(AutoIncrement = false, Name = "PK_umbfyPropertyRules")]
    public Guid Id { get; set; }

    /// <summary>
    /// Content type key the rule belongs to. Indexed because every editor load fetches by
    /// exactly this, which is what keeps rule lookup off a table scan.
    /// </summary>
    [Column("contentTypeKey")]
    [Index(IndexTypes.NonClustered, Name = "IX_umbfyPropertyRules_contentTypeKey", ForColumns = "contentTypeKey")]
    public Guid ContentTypeKey { get; set; }

    /// <summary>Content type alias at the time of writing, for display and diagnostics.</summary>
    [Column("contentTypeAlias")]
    [Length(255)]
    public string ContentTypeAlias { get; set; } = string.Empty;

    /// <summary>Administrator-facing name.</summary>
    [Column("name")]
    [Length(255)]
    public string Name { get; set; } = string.Empty;

    /// <summary>Optional description.</summary>
    [Column("description")]
    [NullSetting(NullSetting = NullSettings.Null)]
    [Length(1000)]
    public string? Description { get; set; }

    /// <summary>Whether the rule is evaluated.</summary>
    [Column("enabled")]
    public bool Enabled { get; set; }

    /// <summary>Evaluation order; lower runs first.</summary>
    [Column("priority")]
    public int Priority { get; set; }

    /// <summary>Specification schema version.</summary>
    [Column("schemaVersion")]
    public int SchemaVersion { get; set; }

    /// <summary>
    /// The JSON wire document holding the condition tree and targets. Stored as NVARCHAR(MAX) so a
    /// rule with many nested conditions is never silently truncated.
    /// </summary>
    [Column("specification")]
    [SpecialDbType(SpecialDbTypes.NVARCHARMAX)]
    public string Specification { get; set; } = string.Empty;

    /// <summary>Creation timestamp.</summary>
    [Column("createdUtc")]
    public DateTime CreatedUtc { get; set; }

    /// <summary>Last update timestamp.</summary>
    [Column("updatedUtc")]
    public DateTime UpdatedUtc { get; set; }

    /// <summary>Backoffice user who created the rule.</summary>
    [Column("createdBy")]
    [NullSetting(NullSetting = NullSettings.Null)]
    [Length(255)]
    public string? CreatedBy { get; set; }

    /// <summary>Backoffice user who last updated the rule.</summary>
    [Column("updatedBy")]
    [NullSetting(NullSetting = NullSettings.Null)]
    [Length(255)]
    public string? UpdatedBy { get; set; }

    /// <summary>Optimistic-concurrency token, incremented on every stored update.</summary>
    [Column("version")]
    public int Version { get; set; }
}

/// <summary>
/// One row per target property of a rule.
/// <para>
/// The authoritative copy of a target is inside <see cref="PropertyRuleDto.Specification"/>.
/// This table exists so the engine can answer "which rules target this property?" and
/// "which rules reference a property that no longer exists?" with an indexed query instead
/// of deserializing every rule in the installation. It is derived data, rewritten whole on
/// every rule save.
/// </para>
/// </summary>
[TableName(PropertyRulesConstants.RuleTargetsTableName)]
[PrimaryKey("id", AutoIncrement = true)]
[ExplicitColumns]
public sealed class PropertyRuleTargetDto
{
    /// <summary>Surrogate key.</summary>
    [Column("id")]
    [PrimaryKeyColumn(AutoIncrement = true, Name = "PK_umbfyPropertyRuleTargets")]
    public int Id { get; set; }

    /// <summary>Owning rule.</summary>
    [Column("ruleId")]
    [ForeignKey(typeof(PropertyRuleDto), Column = "id", Name = "FK_umbfyPropertyRuleTargets_rule")]
    [Index(IndexTypes.NonClustered, Name = "IX_umbfyPropertyRuleTargets_ruleId", ForColumns = "ruleId")]
    public Guid RuleId { get; set; }

    /// <summary>Target property key.</summary>
    [Column("propertyKey")]
    [Index(IndexTypes.NonClustered, Name = "IX_umbfyPropertyRuleTargets_propertyKey", ForColumns = "propertyKey")]
    public Guid PropertyKey { get; set; }

    /// <summary>Target property alias at the time of writing.</summary>
    [Column("propertyAlias")]
    [Length(255)]
    public string PropertyAlias { get; set; } = string.Empty;

    /// <summary>Whether this row records a source (0) or a target (1) reference.</summary>
    [Column("referenceKind")]
    public int ReferenceKind { get; set; }
}
