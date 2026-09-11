namespace UMBFY.Umbraco.Collaboration.Configuration;

public sealed class CollaborationOptions
{
    public const string SectionName = CollaborationConstants.OptionsSectionName;

    public bool Enabled { get; set; } = true;

    public PresenceOptions Presence { get; set; } = new();

    public DistributedCollaborationOptions Distributed { get; set; } = new();

    public CollaborationPrivacyOptions Privacy { get; set; } = new();
}
