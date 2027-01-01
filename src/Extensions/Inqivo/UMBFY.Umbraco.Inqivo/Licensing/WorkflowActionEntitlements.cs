using UMBFY.Umbraco.Inqivo.Domain.Workflows;

namespace UMBFY.Umbraco.Inqivo.Licensing;

/// <summary>Free native email is independent of the Hub. All other executable actions require advanced automation.
/// CRM-producing and webhook actions additionally require their corresponding paid capability.</summary>
internal static class WorkflowActionEntitlements
{
    internal static bool Allows(string alias, InqivoEntitlementSnapshot? licence, DateTimeOffset now)
    {
        if (WorkflowEmailPolicy.IsEmailAction(alias))
            return true;

        if (licence is null || !licence.AllowsAt(InqivoFeatures.AdvancedWorkflows, now))
            return false;

        return alias switch
        {
            WorkflowLeadPolicy.Alias => licence.AllowsAt(InqivoFeatures.Crm, now),
            WorkflowWebhookPolicy.Alias => licence.AllowsAt(InqivoFeatures.Webhooks, now),
            // Entitlement is additional to, not a replacement for, the registered executable catalogue.
            _ => true,
        };
    }
}
