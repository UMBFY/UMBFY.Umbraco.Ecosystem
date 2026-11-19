using NPoco;
using Umbraco.Cms.Infrastructure.Persistence.DatabaseAnnotations;

namespace UMBFY.Umbraco.EnvironmentManager.Persistence;

/// <summary>
/// Singleton row holding backoffice-owned local settings as JSON.
/// JSON keeps future settings additive without a column migration per field.
/// Secrets are never stored here — inbound API keys live in the protected credential store.
/// </summary>
[TableName(EnvironmentManagerConstants.LocalSettingsTableName)]
[PrimaryKey("id", AutoIncrement = false)]
[ExplicitColumns]
public sealed class LocalSettingsDto
{
    public static readonly Guid SingletonId = Guid.Parse("c1b8d2a4-5f67-4a1b-9c3d-7e0f1a2b3c4d");

    [Column("id")]
    [PrimaryKeyColumn(AutoIncrement = false, Name = "PK_umbfyEnvironmentManagerLocalSettings")]
    public Guid Id { get; set; }

    [Column("settingsJson")]
    [SpecialDbType(SpecialDbTypes.NVARCHARMAX)]
    public string SettingsJson { get; set; } = "{}";

    [Column("updatedUtc")]
    public DateTime UpdatedUtc { get; set; }

    [Column("updatedBy")]
    [NullSetting(NullSetting = NullSettings.Null)]
    [Length(255)]
    public string? UpdatedBy { get; set; }
}
