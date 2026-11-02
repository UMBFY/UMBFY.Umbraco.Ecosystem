namespace UMBFY.Umbraco.EnvironmentManager.Domain.Environments;

/// <summary>
/// Classifies a registered Umbraco environment. Production is an explicit type so later
/// phases can enforce stronger safeguards without treating URLs as authoritative identity.
/// </summary>
public enum EnvironmentType
{
    Local = 0,
    Development = 1,
    Testing = 2,
    Staging = 3,
    Production = 4,
    Custom = 5,
}
