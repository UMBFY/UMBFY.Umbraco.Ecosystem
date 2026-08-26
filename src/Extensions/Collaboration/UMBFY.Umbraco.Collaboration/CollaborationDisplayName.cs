namespace UMBFY.Umbraco.Collaboration;

/// <summary>
/// Safe collaborator display names — never fall back to email addresses (COL-09).
/// </summary>
public static class CollaborationDisplayName
{
    public const string NeutralFallback = "Backoffice user";

    public static string Sanitize(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return NeutralFallback;
        }

        string trimmed = value.Trim();
        if (trimmed.Length > CollaborationInputLimits.MaxDisplayNameLength)
        {
            trimmed = trimmed[..CollaborationInputLimits.MaxDisplayNameLength];
        }

        // Do not expose login/email as a "display name".
        if (trimmed.Contains('@', StringComparison.Ordinal))
        {
            return NeutralFallback;
        }

        return trimmed;
    }
}
