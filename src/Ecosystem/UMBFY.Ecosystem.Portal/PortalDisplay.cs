using UMBFY.Ecosystem.Ui;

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

    public static string RelativeTime(DateTimeOffset? utc) => UiFormat.RelativeTime(utc);

    public static string Initials(string? name) => UiFormat.Initials(name);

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
