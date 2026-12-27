namespace UMBFY.Umbraco.Collaboration.Configuration;

/// <summary>Site-wide schedule for recipient-scoped, in-app task reminders.</summary>
public sealed class EditorialTaskReminderOptions
{
    public const string SectionName = CollaborationOptions.SectionName + ":TaskReminders";

    public bool Enabled { get; set; } = true;
    public string TimeZoneId { get; set; } = "UTC";
    public int LeadDays { get; set; } = 1;
    public int IntervalSeconds { get; set; } = 60;

    public bool TryGetTimeZone(out TimeZoneInfo? timeZone)
    {
        timeZone = null;
        return LeadDays is >= 0 and <= 30 && IntervalSeconds is >= 5 and <= 3600 &&
            !string.IsNullOrWhiteSpace(TimeZoneId) && TimeZoneInfo.TryFindSystemTimeZoneById(TimeZoneId, out timeZone);
    }
}
