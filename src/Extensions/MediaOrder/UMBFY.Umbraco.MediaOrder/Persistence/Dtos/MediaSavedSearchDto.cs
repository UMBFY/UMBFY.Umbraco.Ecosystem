using NPoco;
using Umbraco.Cms.Infrastructure.Persistence.DatabaseAnnotations;

namespace UMBFY.Umbraco.MediaOrder.Persistence.Dtos;

[TableName(MediaOrderPersistenceConstants.SavedSearchTableName)]
[PrimaryKey("id", AutoIncrement = true)]
[ExplicitColumns]
public sealed class MediaSavedSearchDto
{
    [Column("id")]
    [PrimaryKeyColumn(AutoIncrement = true, Name = "PK_umbfyMediaOrderSavedSearch")]
    public int Id { get; set; }

    [Column("searchKey")]
    [Index(IndexTypes.UniqueNonClustered, Name = "IX_umbfyMediaOrderSavedSearch_searchKey", ForColumns = "searchKey")]
    public Guid SearchKey { get; set; }

    [Column("userKey")]
    [Index(IndexTypes.NonClustered, Name = "IX_umbfyMediaOrderSavedSearch_userKey", ForColumns = "userKey")]
    public Guid UserKey { get; set; }

    [Column("name")]
    [Length(120)]
    public string Name { get; set; } = string.Empty;

    [Column("definitionJson")]
    [SpecialDbType(SpecialDbTypes.NVARCHARMAX)]
    public string DefinitionJson { get; set; } = "{}";

    [Column("createdUtc")]
    public DateTime CreatedUtc { get; set; }

    [Column("updatedUtc")]
    public DateTime UpdatedUtc { get; set; }
}
