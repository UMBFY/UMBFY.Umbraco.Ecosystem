using NPoco;
using Umbraco.Cms.Infrastructure.Persistence.DatabaseAnnotations;

namespace UMBFY.Umbraco.ContentStudio.Persistence.Dtos;

[TableName(ContentStudioPersistenceConstants.BizDiscoveryItemTableName)]
[PrimaryKey("id", AutoIncrement = false)]
[ExplicitColumns]
public sealed class BusinessDiscoveryItemDto
{
    [Column("id")]
    [PrimaryKeyColumn(AutoIncrement = false, Name = "PK_umbfyCSDiscoveryItem")]
    public Guid Id { get; set; }

    [Column("proposalId")]
    [ForeignKey(typeof(BusinessDiscoveryProposalDto), Name = "FK_umbfyCSDiscoveryItem_proposal")]
    [Index(IndexTypes.NonClustered, Name = "IX_umbfyCSDiscoveryItem_proposal", ForColumns = "proposalId")]
    public Guid ProposalId { get; set; }

    [Column("fieldPath")]
    [Length(128)]
    public string FieldPath { get; set; } = string.Empty;

    [Column("documentKind")]
    [Length(16)]
    public string DocumentKind { get; set; } = string.Empty;

    [Column("operationType")]
    [Length(32)]
    public string OperationType { get; set; } = string.Empty;

    [Column("currentValue")]
    [SpecialDbType(SpecialDbTypes.NVARCHARMAX)]
    [NullSetting(NullSetting = NullSettings.Null)]
    public string? CurrentValue { get; set; }

    [Column("proposedValue")]
    [SpecialDbType(SpecialDbTypes.NVARCHARMAX)]
    [NullSetting(NullSetting = NullSettings.Null)]
    public string? ProposedValue { get; set; }

    [Column("sourceIdsJson")]
    [SpecialDbType(SpecialDbTypes.NVARCHARMAX)]
    public string SourceIdsJson { get; set; } = "[]";

    [Column("itemIdsJson")]
    [SpecialDbType(SpecialDbTypes.NVARCHARMAX)]
    public string ItemIdsJson { get; set; } = "[]";

    [Column("evidenceClass")]
    [Length(32)]
    public string EvidenceClass { get; set; } = string.Empty;

    [Column("reason")]
    [Length(2000)]
    public string Reason { get; set; } = string.Empty;

    [Column("validationStatus")]
    [Length(32)]
    public string ValidationStatus { get; set; } = string.Empty;

    [Column("reviewStatus")]
    [Length(32)]
    public string ReviewStatus { get; set; } = string.Empty;

    [Column("itemState")]
    [Length(32)]
    public string ItemState { get; set; } = string.Empty;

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