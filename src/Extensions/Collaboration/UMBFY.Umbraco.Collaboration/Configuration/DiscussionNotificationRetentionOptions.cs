namespace UMBFY.Umbraco.Collaboration.Configuration;

/// <summary>Age-based expiry for read or dismissed inbox entries. Unread entries are never expired.</summary>
public sealed class DiscussionNotificationRetentionOptions
{
    public const string SectionName = CollaborationOptions.SectionName + ":NotificationRetention";
    public bool Enabled { get; set; } = true;
    public int RetentionDays { get; set; } = 90;
    public int IntervalMinutes { get; set; } = 5;

    public bool IsValid => RetentionDays is >= 1 and <= 3650 && IntervalMinutes is >= 1 and <= 1440;
}
