namespace UMBFY.Ecosystem.Portal;

public static class PortalDisplay
{
    public static string EnvironmentLabel(string? environment) =>
        environment?.Trim() switch
        {
            "Production" => "Production",
            "Staging" => "Staging",
            "Development" => "Development",
            "Test" or "Unknown" or "" or null => "Other",
            _ => environment!,
        };

    public static string SupportStatusLabel(string? status) =>
        status?.Trim() switch
        {
            "Received" => "Submitted",
            "Triaged" => "In review",
            "InProgress" => "In progress",
            "Resolved" => "Resolved",
            "Rejected" => "Closed",
            "Closed" => "Closed",
            _ => status ?? "Unknown",
        };

    public static string RelativeTime(DateTimeOffset? utc)
    {
        if (utc is null)
        {
            return "Never";
        }

        TimeSpan delta = DateTimeOffset.UtcNow - utc.Value;
        if (delta < TimeSpan.FromMinutes(1))
        {
            return "Just now";
        }

        if (delta < TimeSpan.FromHours(1))
        {
            int minutes = Math.Max(1, (int)delta.TotalMinutes);
            return $"{minutes} minute{(minutes == 1 ? string.Empty : "s")} ago";
        }

        if (delta < TimeSpan.FromDays(1))
        {
            int hours = Math.Max(1, (int)delta.TotalHours);
            return $"{hours} hour{(hours == 1 ? string.Empty : "s")} ago";
        }

        if (delta < TimeSpan.FromDays(2))
        {
            return "Yesterday";
        }

        return utc.Value.ToString("d MMM yyyy");
    }

    public static string InstallationTitle(string? displayName, string? domain, Guid id)
    {
        if (!string.IsNullOrWhiteSpace(displayName))
        {
            return displayName;
        }

        if (!string.IsNullOrWhiteSpace(domain))
        {
            return domain;
        }

        return "Installation";
    }
}
