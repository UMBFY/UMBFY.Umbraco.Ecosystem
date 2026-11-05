using NPoco;
using Umbraco.Cms.Infrastructure.Persistence.DatabaseAnnotations;

namespace UMBFY.Umbraco.MediaOrder.Persistence.Dtos;

[TableName(MediaOrderPersistenceConstants.FavoriteTableName)]
[PrimaryKey("id", AutoIncrement = true)]
[ExplicitColumns]
public sealed class MediaFavoriteDto
{
    [Column("id")]
    [PrimaryKeyColumn(AutoIncrement = true, Name = "PK_umbfyMediaOrderFavorite")]
    public int Id { get; set; }

    [Column("userKey")]
    [Index(IndexTypes.UniqueNonClustered, Name = "IX_umbfyMediaOrderFavorite_user_media", ForColumns = "userKey,mediaKey")]
    public Guid UserKey { get; set; }

    [Column("mediaKey")]
    [Index(IndexTypes.NonClustered, Name = "IX_umbfyMediaOrderFavorite_mediaKey", ForColumns = "mediaKey")]
    public Guid MediaKey { get; set; }

    [Column("createdUtc")]
    public DateTime CreatedUtc { get; set; }
}
