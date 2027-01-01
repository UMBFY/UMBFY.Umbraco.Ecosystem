using UMBFY.Umbraco.Inqivo.Application.Forms;
using UMBFY.Umbraco.Inqivo.Domain.Workflows;
using UMBFY.Umbraco.Inqivo.Licensing;
using UMBFY.Umbraco.Inqivo.Persistence.Workflows;
using UMBFY.Umbraco.Inqivo.Security;

namespace UMBFY.Umbraco.Inqivo.Application.Workflows;

internal sealed record WorkflowDesignerView(WorkflowDesignerSnapshot Snapshot, bool CanManage, bool DeliveryEnabled = false,
    bool LeadAutomationEnabled = false, bool WebhookDeliveryEnabled = false, bool PaidActionsRestricted = false);

internal sealed class WorkflowManagement(IWorkflowAccessResolver resolver, NPocoWorkflowConfigurationStore store, IInqivoEntitlements entitlements,
    WorkflowEmailDelivery? email = null, WorkflowLeadAutomation? leads = null, WorkflowWebhookDelivery? webhook = null)
{
    public async Task<FormResult<WorkflowDesignerView>> GetAsync(Guid root, Guid formId, CancellationToken ct)
    {
        FormSiteAccess? view = await resolver.ResolveViewAsync(root, ct).ConfigureAwait(false);
        if (!Valid(view, root))
            return new(FormOperationStatus.Forbidden);
        FormSiteAccess? manage = await resolver.ResolveManageAsync(root, ct).ConfigureAwait(false);
        InqivoEntitlementSnapshot licence = await entitlements.GetAsync(ct).ConfigureAwait(false);
        FormSiteAccess? current = await resolver.ResolveViewAsync(root, ct).ConfigureAwait(false);
        ct.ThrowIfCancellationRequested();
        if (!Valid(current, root) || current != view)
            return new(FormOperationStatus.Forbidden);
        WorkflowEntitlementAccess visibility = WorkflowActionEntitlements.Access(licence, DateTimeOffset.UtcNow);
        FormResult<WorkflowDesignerSnapshot> result = store.GetDesigner(current!, formId, visibility);
        // Discard even a successful projection if grants or entitlement changed while it was read.
        FormSiteAccess? refreshedManage = await resolver.ResolveManageAsync(root, ct).ConfigureAwait(false);
        InqivoEntitlementSnapshot refreshed = await entitlements.GetAsync(ct).ConfigureAwait(false);
        if (await resolver.ResolveViewAsync(root, ct).ConfigureAwait(false) != current
            || visibility != WorkflowActionEntitlements.Access(refreshed, DateTimeOffset.UtcNow)
            || visibility != WorkflowActionEntitlements.Access(licence, DateTimeOffset.UtcNow))
            return new(FormOperationStatus.Forbidden);
        if (result.Status != FormOperationStatus.Success || result.Value is null)
            return new(result.Status, Issues: result.Issues);
        return new(FormOperationStatus.Success, new(result.Value, !result.Value.ConfigurationLocked && manage == current && refreshedManage == current,
            email?.GetPolicy(root)?.HasAny == true,
            visibility.Allows(WorkflowLeadPolicy.Alias) && leads?.GetPolicy(root) is not null,
            visibility.Allows(WorkflowWebhookPolicy.Alias) && webhook?.GetPolicy(root) is not null,
            !visibility.AllPaid));
    }

    public async Task<FormResult<WorkflowVersionSummary>> PublishAsync(Guid root, Guid formId, Guid formVersionId,
        int expectedVersion, WorkflowDefinition definition, CancellationToken ct)
    {
        FormSiteAccess? access = await resolver.ResolveManageAsync(root, ct).ConfigureAwait(false);
        if (!Valid(access, root))
            return new(FormOperationStatus.Forbidden);
        InqivoEntitlementSnapshot licence = await entitlements.GetAsync(ct).ConfigureAwait(false);
        if (await resolver.ResolveManageAsync(root, ct).ConfigureAwait(false) != access)
            return new(FormOperationStatus.Forbidden);
        ct.ThrowIfCancellationRequested();
        return store.Publish(access!, formId, formVersionId, expectedVersion, definition, licence);
    }

    private static bool Valid(FormSiteAccess? access, Guid root) =>
        root != Guid.Empty && access is not null && access.SiteRootKey == root && access.ActorKey != Guid.Empty;
}
