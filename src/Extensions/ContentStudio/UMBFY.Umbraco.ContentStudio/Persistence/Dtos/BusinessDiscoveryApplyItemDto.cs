using NPoco;
using Umbraco.Cms.Infrastructure.Persistence.DatabaseAnnotations;

namespace UMBFY.Umbraco.ContentStudio.Persistence.Dtos;

[TableName(ContentStudioPersistenceConstants.BizDiscoveryApplyItemTableName)]
[PrimaryKey("id", AutoIncrement = false)]
[ExplicitColumns]
public sealed class BusinessDiscoveryApplyItemDto
{
    [Column("id")]
    [PrimaryKeyColumn(AutoIncrement = false, Name = "PK_umbfyCSBizDiscoveryApplyItem")]
    public Guid Id { get; set; }

    [Column("applyId")]
    [ForeignKey(typeof(BusinessDiscoveryApplyDto), Name = "FK_umbfyCSBizDiscoveryApplyItem_apply")]
    public Guid ApplyId { get; set; }

    [Column("proposalItemId")]
    public Guid ProposalItemId { get; set; }

    [Column("fieldPath")]
    [Length(128)]
    public string FieldPath { get; set; } = string.Empty;

    [Column("documentKind")]
    [Length(32)]
    public string DocumentKind { get; set; } = string.Empty;

    [Column("outcome")]
    [Length(32)]
    public string Outcome { get; set; } = string.Empty;

    [Column("expectedValue")]
    [SpecialDbType(SpecialDbTypes.NVARCHARMAX)]
    public string ExpectedValue { get; set; } = string.Empty;

    [Column("detail")]
    [Length(1024)]
    public string Detail { get; set; } = string.Empty;
}