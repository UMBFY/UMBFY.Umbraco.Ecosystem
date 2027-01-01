namespace UMBFY.Umbraco.Inqivo.Licensing;

/// <summary>Stable keys shared by subscriptions and one-time purchases. Core features never need a licence.</summary>
internal sealed record InqivoFeature(string Key, string Name, string Group, bool Core = false);

internal static class InqivoFeatures
{
    internal const string Forms = "inqivo.forms";
    internal const string Records = "inqivo.records";
    internal const string CsvExport = "inqivo.csv-export";
    internal const string Email = "inqivo.email";
    internal const string FormPicker = "inqivo.form-picker";
    internal const string Privacy = "inqivo.privacy";
    internal const string Crm = "inqivo.crm";
    internal const string AdvancedWorkflows = "inqivo.advanced-workflows";
    internal const string Webhooks = "inqivo.webhooks";
    internal const string Analytics = "inqivo.analytics";

    internal static IReadOnlyList<InqivoFeature> All { get; } = Array.AsReadOnly<InqivoFeature>(
    [
        new(Forms, "Form builder, publishing and version history", "Forms", Core: true),
        new(Records, "Public submissions and records", "Forms", Core: true),
        new(CsvExport, "Submission CSV export", "Forms", Core: true),
        new(Email, "Notification and confirmation email", "Automation", Core: true),
        new(FormPicker, "Form Picker and Starter Kit integration", "Forms", Core: true),
        new(Privacy, "Authorized personal data erasure", "Privacy", Core: true),
        new(Crm, "Contacts, leads and follow-up", "CRM"),
        new(AdvancedWorkflows, "Advanced submission automation and diagnostics", "Automation"),
        new(Webhooks, "Webhook delivery", "Automation"),
        new(Analytics, "Submission, lead and workflow analytics", "Reporting"),
    ]);
}
