namespace UMBFY.Umbraco.Shared.Configuration;

/// <summary>Reusable Hub configuration field kinds. Packages may also supply a custom element.</summary>
public enum UmbfyConfigurationFieldType
{
    Boolean = 0,
    String = 1,
    Integer = 2,
    Select = 3,
    MultiSelect = 4,
    Url = 5,
    NumericRange = 6,
    Secret = 7,
}
