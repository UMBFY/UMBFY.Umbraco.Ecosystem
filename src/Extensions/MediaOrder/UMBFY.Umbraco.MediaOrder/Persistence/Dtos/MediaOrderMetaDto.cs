using NPoco;
using Umbraco.Cms.Infrastructure.Persistence.DatabaseAnnotations;

namespace UMBFY.Umbraco.MediaOrder.Persistence.Dtos;

[TableName(MediaOrderPersistenceConstants.MetaTableName)]
[PrimaryKey("metaKey", AutoIncrement = false)]
[ExplicitColumns]
public sealed class MediaOrderMetaDto
{
    [Column("metaKey")]
    [PrimaryKeyColumn(AutoIncrement = false, Name = "PK_umbfyMediaOrderMeta")]
    [Length(100)]
    public string MetaKey { get; set; } = string.Empty;

    [Column("metaValue")]
    [NullSetting(NullSetting = NullSettings.Null)]
    [Length(2000)]
    public string? MetaValue { get; set; }
}

/// <summary>
/// Explicit column projection — never materialize bare Guid columns across SQLite/SQL Server.
/// </summary>
[ExplicitColumns]
public sealed class GuidKeyDto
{
    [Column("mediaKey")]
    public Guid MediaKey { get; set; }
}
