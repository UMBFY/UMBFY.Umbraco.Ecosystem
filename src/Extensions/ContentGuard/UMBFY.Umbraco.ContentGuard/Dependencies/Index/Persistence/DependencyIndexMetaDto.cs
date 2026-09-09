using NPoco;
using Umbraco.Cms.Infrastructure.Persistence.DatabaseAnnotations;

namespace UMBFY.Umbraco.ContentGuard.Dependencies.Index.Persistence;

[TableName(ContentGuardIndexConstants.MetaTableName)]
[PrimaryKey("metaKey", AutoIncrement = false)]
[ExplicitColumns]
public sealed class DependencyIndexMetaDto
{
    [Column("metaKey")]
    [PrimaryKeyColumn(AutoIncrement = false, Name = "PK_umbfyContentGuardIndexMeta")]
    [Length(100)]
    public string MetaKey { get; set; } = string.Empty;

    [Column("metaValue")]
    [NullSetting(NullSetting = NullSettings.Null)]
    [Length(2000)]
    public string? MetaValue { get; set; }
}
