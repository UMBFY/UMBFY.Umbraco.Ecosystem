using UMBFY.Umbraco.Inqivo.Application.Forms;
using UMBFY.Umbraco.Inqivo.Domain.Workflows;
using UMBFY.Umbraco.Inqivo.Persistence.Workflows;
using UMBFY.Umbraco.Inqivo.Security;

namespace UMBFY.Umbraco.Inqivo.Application.Workflows;

internal sealed record WorkflowDesignerView(WorkflowDesignerSnapshot Snapshot, bool CanManage, bool DeliveryEnabled = false, bool LeadAutomationEnabled = false, bool WebhookDeliveryEnabled = false);

internal sealed class WorkflowManagement(IWorkflowAccessResolver resolver, NPocoWorkflowConfigurationStore store, WorkflowEmailDelivery? email = null, WorkflowLeadAutomation? leads = null, WorkflowWebhookDelivery? webhook = null)
{
    public async Task<FormResult<WorkflowDesignerView>> GetAsync(Guid root, Guid formId, CancellationToken ct)
    {
        FormSiteAccess? view = await resolver.ResolveViewAsync(root, ct).ConfigureAwait(false);
        if (!Valid(view, root))
            return new(FormOperationStatus.Forbidden);
        FormSiteAccess? manage = await resolver.ResolveManageAsync(root, ct).ConfigureAwait(false);
        // Recheck the view grant after the second native scope resolution, before reading any data.
        FormSiteAccess? current = await resolver.ResolveViewAsync(root, ct).ConfigureAwait(false);
        ct.ThrowIfCancellationRequested();
        if (!Valid(current, root) || current != view)
            return new(FormOperationStatus.Forbidden);
        FormResult<WorkflowDesignerSnapshot> result = store.GetDesigner(current!, formId);
        if (result.Status != FormOperationStatus.Success || result.Value is null)
            return new(result.Status, Issues: result.Issues);
        return new(FormOperationStatus.Success, new(result.Value, manage == current, email?.GetPolicy(root)?.HasAny == true, leads?.GetPolicy(root) is not null, webhook?.GetPolicy(root) is not null));
    }

    public async Task<FormResult<WorkflowVersionSummary>> PublishAsync(Guid root, Guid formId, Guid formVersionId,
        int expectedVersion, WorkflowDefinition definition, CancellationToken ct)
    {
        FormSiteAccess? access = await resolver.ResolveManageAsync(root, ct).ConfigureAwait(false);
        ct.ThrowIfCancellationRequested();
        if (!Valid(access, root))
            return new(FormOperationStatus.Forbidden);
        return store.Publish(access!, formId, formVersionId, expectedVersion, definition);
    }

    private static bool Valid(FormSiteAccess? access, Guid root) =>
        root != Guid.Empty && access is not null && access.SiteRootKey == root && access.ActorKey != Guid.Empty;
}
