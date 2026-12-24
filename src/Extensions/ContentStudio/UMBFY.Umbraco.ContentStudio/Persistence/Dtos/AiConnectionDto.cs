using NPoco;
using Umbraco.Cms.Infrastructure.Persistence.DatabaseAnnotations;

namespace UMBFY.Umbraco.ContentStudio.Persistence.Dtos;

/// <summary>Non-secret AI provider connection settings. Credential ciphertext lives in <see cref="AiCredentialDto"/>.</summary>
[TableName(ContentStudioPersistenceConstants.AiConnectionTableName)]
[PrimaryKey("id", AutoIncrement = false)]
[ExplicitColumns]
public sealed class AiConnectionDto
{
    [Column("id")]
    [PrimaryKeyColumn(AutoIncrement = false, Name = "PK_umbfyContentStudioAiConnection")]
    public Guid Id { get; set; }

    /// <summary><see cref="Guid.Empty"/> = installation-wide (sentinel; never NULL).</summary>
    [Column("siteScopeKey")]
    [Index(IndexTypes.UniqueNonClustered, Name = "IX_umbfyCSAiConnection_name", ForColumns = "siteScopeKey,displayName")]
    public Guid SiteScopeKey { get; set; }

    /// <summary><see cref="Guid.Empty"/> = shared / API-key connection; non-empty = personal OAuth owner.</summary>
    [Column("ownerUserKey")]
    public Guid OwnerUserKey { get; set; }

    [Column("providerId")]
    [Length(128)]
    [Index(IndexTypes.NonClustered, Name = "IX_umbfyCSAiConnection_provider", ForColumns = "providerId")]
    public string ProviderId { get; set; } = string.Empty;

    [Column("displayName")]
    [Length(128)]
    public string DisplayName { get; set; } = string.Empty;

    [Column("enabled")]
    public bool Enabled { get; set; }

    [Column("endpointHost")]
    [Length(255)]
    public string EndpointHost { get; set; } = string.Empty;

    [Column("endpointBaseUrl")]
    [Length(1024)]
    public string EndpointBaseUrl { get; set; } = string.Empty;

    [Column("modelId")]
    [Length(255)]
    public string ModelId { get; set; } = string.Empty;

    [Column("authenticationMode")]
    [Length(64)]
    public string AuthenticationMode { get; set; } = string.Empty;

    /// <summary>Non-secret provider settings as a JSON object of string values.</summary>
    [Column("settingsJson")]
    [SpecialDbType(SpecialDbTypes.NVARCHARMAX)]
    public string SettingsJson { get; set; } = "{}";

    /// <summary>More models that jobs may use, see <see cref="Ai.Connections.AiConnectionModelList"/>. Null means only the model above.</summary>
    [Column("allowedModelsJson")]
    [SpecialDbType(SpecialDbTypes.NVARCHARMAX)]
    [NullSetting(NullSetting = NullSettings.Null)]
    public string? AllowedModelsJson { get; set; }

    [Column("credentialId")]
    [NullSetting(NullSetting = NullSettings.Null)]
    public Guid? CredentialId { get; set; }

    /// <summary>Hash of provider id, endpoint host/port and authentication mode; a change invalidates consent.</summary>
    [Column("providerIdentityFingerprint")]
    [Length(128)]
    public string ProviderIdentityFingerprint { get; set; } = string.Empty;

    [Column("status")]
    [Length(64)]
    public string Status { get; set; } = string.Empty;

    [Column("revision")]
    public int Revision { get; set; }

    [Column("createdUtc")]
    public DateTime CreatedUtc { get; set; }

    [Column("createdBy")]
    public Guid CreatedBy { get; set; }

    [Column("updatedUtc")]
    public DateTime UpdatedUtc { get; set; }

    [Column("updatedBy")]
    public Guid UpdatedBy { get; set; }

    /// <summary>A copy for one job. It is never stored.</summary>
    internal AiConnectionDto With(string modelId, string settingsJson)
    {
        var copy = (AiConnectionDto)MemberwiseClone();
        copy.ModelId = modelId;
        copy.SettingsJson = settingsJson;
        return copy;
    }
}
