using Microsoft.Extensions.Configuration;
using UMBFY.Umbraco.Inqivo.Domain.Submissions;

namespace UMBFY.Umbraco.Inqivo.Domain.Workflows;

internal sealed class WorkflowLeadPolicy
{
    internal const string Path = "UMBFY:Inqivo:WorkflowLead:Sites";
    internal const string Alias = "create-lead";
    internal Guid SiteRootKey { get; }

    private WorkflowLeadPolicy(Guid siteRootKey) => SiteRootKey = siteRootKey;

    internal static WorkflowLeadPolicy? Read(IConfiguration configuration, Guid root)
    {
        if (root == Guid.Empty)
            return null;
        IConfigurationSection enabled = configuration.GetSection($"{Path}:{root:D}:Enabled");
        return !enabled.GetChildren().Any() && bool.TryParse(enabled.Value, out bool value) && value ? new(root) : null;
    }

    internal WorkflowLeadValues? ReadValues(WorkflowAction action, IReadOnlyList<SubmissionFieldInput> fields)
    {
        if (action.ProviderAlias != Alias)
            return null;

        string? name = Value("name");
        string? email = Value("email");
        string? telephone = Value("telephone");
        // The exact canonical receipt has already been validated. Reject incompatible CRM lengths;
        // never silently truncate names or copy free-text messages (including historical mappings).
        if (string.IsNullOrWhiteSpace(name) || name.Length > 200 || name.Any(char.IsControl)
            || email is { Length: > 254 } || telephone is { Length: > 50 })
            return null;
        return new(name, email, telephone);

        string? Value(string key)
        {
            WorkflowFieldBinding? binding = action.Bindings.SingleOrDefault(item => item.Name == key);
            SubmissionFieldInput? field = binding is null ? null : fields.SingleOrDefault(item => item.FieldId == binding.FieldId);
            return field?.Values is { Count: 1 } values && !string.IsNullOrWhiteSpace(values[0]) ? values[0] : null;
        }
    }
}

internal sealed record WorkflowLeadValues(string Name, string? Email, string? Telephone)
{
    public override string ToString() => nameof(WorkflowLeadValues);
}
