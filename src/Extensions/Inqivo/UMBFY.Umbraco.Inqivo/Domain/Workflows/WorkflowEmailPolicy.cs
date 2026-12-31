using System.Net.Mail;
using Microsoft.Extensions.Configuration;
using UMBFY.Umbraco.Inqivo.Domain.Submissions;

namespace UMBFY.Umbraco.Inqivo.Domain.Workflows;

/// <summary>Host-only per-site delivery policy. Never serialized or logged.</summary>
internal sealed class WorkflowEmailPolicy
{
    internal const string Path = "UMBFY:Inqivo:WorkflowEmail:Sites";
    private const int MaxRecipients = 5;
    private readonly string[] recipients;
    private readonly bool confirmation;
    private readonly string from;

    private WorkflowEmailPolicy(Guid siteRootKey, string from, bool confirmation, string[] recipients)
    {
        SiteRootKey = siteRootKey;
        this.from = from;
        this.confirmation = confirmation;
        this.recipients = recipients;
    }

    internal Guid SiteRootKey { get; }
    internal bool HasAny => confirmation || recipients.Length > 0;
    internal static bool IsEmailAction(string alias) => alias is "confirmation-email" or "notification-email";

    internal static WorkflowEmailPolicy? Read(IConfiguration configuration, Guid root, string? from)
    {
        if (root == Guid.Empty || !IsAddress(from))
            return null;
        IConfigurationSection site = configuration.GetSection($"{Path}:{root:D}");
        if (!bool.TryParse(site["Enabled"], out bool enabled) || !enabled)
            return null;
        string? confirmationSetting = site["ConfirmationEnabled"];
        bool confirmation = false;
        if (confirmationSetting is not null && !bool.TryParse(confirmationSetting, out confirmation))
            return null;
        IConfigurationSection list = site.GetSection("NotificationRecipients");
        IConfigurationSection[] entries = list.GetChildren().Take(MaxRecipients + 1).ToArray();
        if (list.Value is not null || entries.Length > MaxRecipients)
            return null;
        var recipients = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (IConfigurationSection entry in entries)
        {
            if (!IsAddress(entry.Value) || entry.GetChildren().Any() || !recipients.Add(entry.Value!))
                return null;
        }
        return new(root, from!, confirmation, recipients.ToArray());
    }

    internal bool CanExecute(string alias) => alias switch
    {
        "confirmation-email" => confirmation,
        "notification-email" => recipients.Length > 0,
        _ => false,
    };

    internal WorkflowEmailMessage? CreateMessage(WorkflowAction action, IReadOnlyList<SubmissionFieldInput> fields)
    {
        if (!CanExecute(action.ProviderAlias))
            return null;
        if (action.ProviderAlias == "notification-email")
            return new(from, recipients.ToArray(), "New form submission",
                "A new form submission has been received. Open Inqivo in the Umbraco backoffice to review it.");

        WorkflowFieldBinding? binding = action.Bindings.SingleOrDefault(value => value.Name == "recipient");
        SubmissionFieldInput? field = binding is null ? null : fields.SingleOrDefault(value => value.FieldId == binding.FieldId);
        string? address = field?.Values is { Count: 1 } values ? values[0] : null;
        return IsAddress(address)
            ? new(from, [address!], "Submission received", "Thank you. Your form submission has been received.")
            : null;
    }

    private static bool IsAddress(string? value) =>
        value is { Length: > 0 and <= 254 } && !value.Any(char.IsWhiteSpace) && !value.Any(char.IsControl)
        && MailAddress.TryCreate(value, out MailAddress? parsed) && parsed.Address == value && parsed.DisplayName.Length == 0;

    public override string ToString() => nameof(WorkflowEmailPolicy);
}

internal sealed record WorkflowEmailMessage(string From, string[] To, string Subject, string Body)
{
    public override string ToString() => nameof(WorkflowEmailMessage);
}
