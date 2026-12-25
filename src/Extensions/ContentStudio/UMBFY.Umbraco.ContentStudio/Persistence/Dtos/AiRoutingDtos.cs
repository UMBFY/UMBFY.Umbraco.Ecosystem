using NPoco;
using Umbraco.Cms.Infrastructure.Persistence.DatabaseAnnotations;

namespace UMBFY.Umbraco.ContentStudio.Persistence.Dtos;

/// <summary>Which AI model does which work on one website, and what follows when its limit is reached.</summary>
[TableName(ContentStudioPersistenceConstants.AiDefaultsTableName)]
[PrimaryKey("siteRootKey", AutoIncrement = false)]
[ExplicitColumns]
public sealed class AiDefaultsDto
{
    [Column("siteRootKey")]
    [PrimaryKeyColumn(AutoIncrement = false, Name = "PK_umbfyContentStudioAiDefaults")]
    public Guid SiteRootKey { get; set; }

    /// <summary>For each task the models in the order in which they are used.</summary>
    [Column("choicesJson")]
    [SpecialDbType(SpecialDbTypes.NVARCHARMAX)]
    public string ChoicesJson { get; set; } = "{}";

    [Column("revision")]
    public int Revision { get; set; }

    [Column("updatedUtc")]
    public DateTime UpdatedUtc { get; set; }

    [Column("updatedBy")]
    public Guid UpdatedBy { get; set; }
}

/// <summary>Switches an installed AI package off with all its connections. No row means on.</summary>
[TableName(ContentStudioPersistenceConstants.AiConnectorTableName)]
[PrimaryKey("providerId", AutoIncrement = false)]
[ExplicitColumns]
public sealed class AiConnectorDto
{
    [Column("providerId")]
    [Length(128)]
    [PrimaryKeyColumn(AutoIncrement = false, Name = "PK_umbfyContentStudioAiConnector")]
    public string ProviderId { get; set; } = string.Empty;

    [Column("enabled")]
    public bool Enabled { get; set; }

    [Column("updatedUtc")]
    public DateTime UpdatedUtc { get; set; }

    [Column("updatedBy")]
    public Guid UpdatedBy { get; set; }
}
