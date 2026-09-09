using NPoco;

namespace UMBFY.Umbraco.ContentGuard.Dependencies.Index.Persistence;

/// <summary>
/// Typed projection for distinct source-key queries.
/// NPoco bare Guid column materialization is unreliable across SQLite/SQL Server providers;
/// always map Guid columns through an explicit DTO property.
/// </summary>
internal sealed class GuidKeyDto
{
    [Column("sourceKey")]
    public Guid SourceKey { get; set; }
}
