using UMBFY.Umbraco.Inqivo.Domain.Workflows;

namespace UMBFY.Umbraco.Inqivo.Licensing;

/// <summary>A detached decision for one read or database fence. Email remains Free; additional action keys are explicit.</summary>
internal readonly record struct WorkflowEntitlementAccess(bool Advanced, bool Crm, bool Webhooks)
{
    internal bool AllPaid => Advanced && Crm && Webhooks;

    internal bool Allows(string alias) => WorkflowEmailPolicy.IsEmailAction(alias) || Advanced && (alias switch
    {
        WorkflowLeadPolicy.Alias => Crm,
        WorkflowWebhookPolicy.Alias => Webhooks,
        _ => true,
    });

    internal bool Allows(WorkflowDefinition definition)
    {
        foreach (WorkflowAction action in definition.Actions)
            if (!Allows(action.ProviderAlias))
                return false;
        return true;
    }
}

/// <summary>Free native email is independent of the Hub. All other actions require advanced automation.
/// CRM-producing and webhook actions additionally require their corresponding paid capability.</summary>
internal static class WorkflowActionEntitlements
{
    internal static WorkflowEntitlementAccess Access(InqivoEntitlementSnapshot? licence, DateTimeOffset now) =>
        new(licence?.AllowsAt(InqivoFeatures.AdvancedWorkflows, now) == true,
            licence?.AllowsAt(InqivoFeatures.Crm, now) == true,
            licence?.AllowsAt(InqivoFeatures.Webhooks, now) == true);

    internal static bool Allows(string alias, InqivoEntitlementSnapshot? licence, DateTimeOffset now) =>
        Access(licence, now).Allows(alias);
}
