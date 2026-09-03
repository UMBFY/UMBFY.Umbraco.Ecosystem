namespace UMBFY.Umbraco.ContentGuard.Configuration;

public sealed class ContentGuardOptions
{
    public const string SectionName = ContentGuardConstants.OptionsSectionName;

    public bool Enabled { get; init; } = true;
}
