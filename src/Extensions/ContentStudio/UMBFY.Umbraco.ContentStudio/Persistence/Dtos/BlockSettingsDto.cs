using NPoco;
using Umbraco.Cms.Infrastructure.Persistence.DatabaseAnnotations;

namespace UMBFY.Umbraco.ContentStudio.Persistence.Dtos;

/// <summary>What a person, or AI on their request, decided about one block type. A block without a row works automatically.</summary>
[TableName(ContentStudioPersistenceConstants.BlockSettingsTableName)]
[PrimaryKey("contentTypeKey", AutoIncrement = false)]
[ExplicitColumns]
public sealed class BlockSettingsDto
{
    [Column("contentTypeKey")]
    [PrimaryKeyColumn(AutoIncrement = false, Name = "PK_umbfyContentStudioBlockSettings")]
    public Guid ContentTypeKey { get; set; }

    [Column("contentTypeAlias")]
    [Length(255)]
    public string ContentTypeAlias { get; set; } = string.Empty;

    /// <summary>What the block is good for. Empty means that Content Studio works it out.</summary>
    [Column("purpose")]
    [Length(64)]
    public string Purpose { get; set; } = string.Empty;

    /// <summary>Who chose the purpose. Empty when nobody did.</summary>
    [Column("purposeSetBy")]
    [Length(32)]
    public string PurposeSetBy { get; set; } = string.Empty;

    [Column("aiMayUse")]
    public bool AiMayUse { get; set; } = true;

    /// <summary>The fields with a decision or a note, as JSON.</summary>
    [Column("fieldsJson")]
    [SpecialDbType(SpecialDbTypes.NVARCHARMAX)]
    public string FieldsJson { get; set; } = "[]";

    [Column("revision")]
    public int Revision { get; set; }

    [Column("updatedUtc")]
    public DateTime UpdatedUtc { get; set; }

    [Column("updatedBy")]
    public Guid UpdatedBy { get; set; }
}
