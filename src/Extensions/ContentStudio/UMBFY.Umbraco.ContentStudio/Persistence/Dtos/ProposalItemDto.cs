using NPoco;
using Umbraco.Cms.Infrastructure.Persistence.DatabaseAnnotations;

namespace UMBFY.Umbraco.ContentStudio.Persistence.Dtos;

/// <summary>Per-property generated value and decision state. Proposed values are validated package-owned text only.</summary>
[TableName(ContentStudioPersistenceConstants.ProposalItemTableName)]
[PrimaryKey("id", AutoIncrement = false)]
[ExplicitColumns]
public sealed class ProposalItemDto
{
    [Column("id")]
    [PrimaryKeyColumn(AutoIncrement = false, Name = "PK_umbfyContentStudioProposalItem")]
    public Guid Id { get; set; }

    [Column("proposalId")]
    [ForeignKey(typeof(ProposalDto), Name = "FK_umbfyCSProposalItem_proposal")]
    [Index(IndexTypes.NonClustered, Name = "IX_umbfyCSProposalItem_proposal", ForColumns = "proposalId")]
    public Guid ProposalId { get; set; }

    [Column("role")]
    [Length(64)]
    public string Role { get; set; } = string.Empty;

    [Column("propertyTypeKey")]
    public Guid PropertyTypeKey { get; set; }

    [Column("propertyAlias")]
    [Length(255)]
    public string PropertyAlias { get; set; } = string.Empty;

    [Column("culture")]
    [Length(32)]
    public string Culture { get; set; } = string.Empty;

    [Column("editorKind")]
    [Length(32)]
    public string EditorKind { get; set; } = string.Empty;

    [Column("bindingFingerprint")]
    [Length(128)]
    public string BindingFingerprint { get; set; } = string.Empty;

    [Column("beforeValueHash")]
    [Length(128)]
    public string BeforeValueHash { get; set; } = string.Empty;

    /// <summary>Current value snapshot for review/diff. Subject to retention purge (OD-07).</summary>
    [Column("beforeValue")]
    [SpecialDbType(SpecialDbTypes.NVARCHARMAX)]
    [NullSetting(NullSetting = NullSettings.Null)]
    public string? BeforeValue { get; set; }

    [Column("proposedValue")]
    [SpecialDbType(SpecialDbTypes.NVARCHARMAX)]
    [NullSetting(NullSetting = NullSettings.Null)]
    public string? ProposedValue { get; set; }

    [Column("constraintsJson")]
    [SpecialDbType(SpecialDbTypes.NVARCHARMAX)]
    public string ConstraintsJson { get; set; } = "{}";

    [Column("rationale")]
    [Length(1024)]
    public string Rationale { get; set; } = string.Empty;

    [Column("itemState")]
    [Length(32)]
    public string ItemState { get; set; } = string.Empty;

    [Column("unsupportedReason")]
    [Length(512)]
    public string UnsupportedReason { get; set; } = string.Empty;

    [Column("decision")]
    [Length(32)]
    public string Decision { get; set; } = string.Empty;

    [Column("decidedBy")]
    public Guid DecidedBy { get; set; }

    [Column("decidedUtc")]
    [NullSetting(NullSetting = NullSettings.Null)]
    public DateTime? DecidedUtc { get; set; }

    [Column("sortOrder")]
    public int SortOrder { get; set; }
}
