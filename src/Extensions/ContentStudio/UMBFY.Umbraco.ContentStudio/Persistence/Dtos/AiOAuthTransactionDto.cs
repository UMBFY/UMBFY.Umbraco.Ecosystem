using NPoco;
using Umbraco.Cms.Infrastructure.Persistence.DatabaseAnnotations;

namespace UMBFY.Umbraco.ContentStudio.Persistence.Dtos;

[TableName(ContentStudioPersistenceConstants.AiOAuthTransactionTableName)]
[PrimaryKey("id", AutoIncrement = false)]
[ExplicitColumns]
public sealed class AiOAuthTransactionDto
{
    [Column("id")]
    [PrimaryKeyColumn(AutoIncrement = false, Name = "PK_umbfyCSAiOAuthTxn")]
    public Guid Id { get; set; }

    [Column("state")]
    [Length(128)]
    [Index(IndexTypes.UniqueNonClustered, Name = "IX_umbfyCSAiOAuthTxn_state", ForColumns = "state")]
    public string State { get; set; } = string.Empty;

    [Column("nonce")]
    [Length(128)]
    public string Nonce { get; set; } = string.Empty;

    [Column("redirectUri")]
    [Length(2048)]
    public string RedirectUri { get; set; } = string.Empty;

    [Column("codeVerifierProtected")]
    [SpecialDbType(SpecialDbTypes.NVARCHARMAX)]
    public string CodeVerifierProtected { get; set; } = string.Empty;

    [Column("providerId")]
    [Length(128)]
    public string ProviderId { get; set; } = string.Empty;

    [Column("connectionId")]
    [NullSetting(NullSetting = NullSettings.Null)]
    [ForeignKey(typeof(AiConnectionDto), Name = "FK_umbfyCSAiOAuthTxn_connection")]
    public Guid? ConnectionId { get; set; }

    [Column("ownerUserKey")]
    public Guid OwnerUserKey { get; set; }

    [Column("siteScopeKey")]
    public Guid SiteScopeKey { get; set; }

    [Column("clientId")]
    [Length(256)]
    public string ClientId { get; set; } = string.Empty;

    [Column("authorizationEndpoint")]
    [Length(2048)]
    public string AuthorizationEndpoint { get; set; } = string.Empty;

    [Column("tokenEndpoint")]
    [Length(2048)]
    public string TokenEndpoint { get; set; } = string.Empty;

    [Column("scopesJson")]
    [SpecialDbType(SpecialDbTypes.NVARCHARMAX)]
    public string ScopesJson { get; set; } = "[]";

    [Column("createdUtc")]
    public DateTime CreatedUtc { get; set; }

    [Column("expiresUtc")]
    public DateTime ExpiresUtc { get; set; }

    [Column("consumedUtc")]
    [NullSetting(NullSetting = NullSettings.Null)]
    public DateTime? ConsumedUtc { get; set; }

    [Column("correlationId")]
    [Length(64)]
    public string CorrelationId { get; set; } = string.Empty;

    [Column("expectedIss")]
    [Length(512)]
    public string ExpectedIss { get; set; } = string.Empty;

    [Column("expectedAud")]
    [Length(512)]
    public string ExpectedAud { get; set; } = string.Empty;

    [Column("displayName")]
    [Length(128)]
    public string DisplayName { get; set; } = string.Empty;

    [Column("endpointBaseUrl")]
    [Length(1024)]
    public string EndpointBaseUrl { get; set; } = string.Empty;

    [Column("modelId")]
    [Length(255)]
    public string ModelId { get; set; } = string.Empty;

    [Column("requireIdToken")]
    public bool RequireIdToken { get; set; } = true;

    [Column("oidcMetadataAddress")]
    [Length(2048)]
    public string OidcMetadataAddress { get; set; } = string.Empty;

    /// <summary>Expected connection revision when reauthorizing; <c>0</c> for new connections.</summary>
    [Column("expectedConnectionRevision")]
    public int ExpectedConnectionRevision { get; set; }

    /// <summary>Expected credential revision when reauthorizing; <c>0</c> for new connections.</summary>
    [Column("expectedCredentialRevision")]
    public int ExpectedCredentialRevision { get; set; }

    /// <summary>Expected OAuth token revision when reauthorizing; <c>0</c> for new connections.</summary>
    [Column("expectedOAuthTokenRevision")]
    public int ExpectedOAuthTokenRevision { get; set; }
}