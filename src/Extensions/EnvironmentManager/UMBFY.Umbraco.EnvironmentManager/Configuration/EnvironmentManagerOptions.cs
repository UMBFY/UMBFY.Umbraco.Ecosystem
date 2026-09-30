namespace UMBFY.Umbraco.EnvironmentManager.Configuration;

public sealed class EnvironmentManagerOptions
{
    public const string SectionName = EnvironmentManagerConstants.OptionsSectionName;

    /// <summary>Master switch for Environment Manager features.</summary>
    public bool Enabled { get; set; } = true;
}
