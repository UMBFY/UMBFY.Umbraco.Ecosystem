namespace UMBFY.Umbraco.Collaboration.Configuration;

public sealed class CollaborationOptions
{
    public const string SectionName = CollaborationConstants.OptionsSectionName;

    public bool Enabled { get; init; } = true;

    public PresenceOptions Presence { get; init; } = new();

    public DistributedCollaborationOptions Distributed { get; init; } = new();

    public CollaborationPrivacyOptions Privacy { get; init; } = new();
}
