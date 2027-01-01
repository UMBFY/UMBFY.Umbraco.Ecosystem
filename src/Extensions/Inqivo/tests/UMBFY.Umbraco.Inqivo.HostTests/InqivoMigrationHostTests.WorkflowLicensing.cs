using Microsoft.Extensions.DependencyInjection;
using UMBFY.Umbraco.Inqivo.Api.Management;
using UMBFY.Umbraco.Inqivo.Application.Forms;
using UMBFY.Umbraco.Inqivo.Application.Submissions;
using UMBFY.Umbraco.Inqivo.Application.Workflows;
using UMBFY.Umbraco.Inqivo.Domain.Workflows;
using UMBFY.Umbraco.Inqivo.Licensing;
using UMBFY.Umbraco.Inqivo.Persistence.Submissions;
using UMBFY.Umbraco.Inqivo.Persistence.Workflows;
using IScopeProvider = Umbraco.Cms.Infrastructure.Scoping.IScopeProvider;
using Xunit;

namespace UMBFY.Umbraco.Inqivo.HostTests;

public sealed partial class InqivoMigrationHostTests
{
    private static InqivoEntitlementSnapshot FullWorkflowLicence =>
        InqivoEntitlementSnapshot.Resolve(true, null, DateTimeOffset.UtcNow);
    private static WorkflowEntitlementAccess FullWorkflowVisibility => new(true, true, true);

    [Fact]
    public async Task WorkflowLicence_FreeEmailAndScopedHistoryRemainAvailable_PaidDataReturnsOnRenewal()
    {
        var access = NewAccess();
        var form = SubmissionDefinition();
        var attempt = CreatePublishedAttempt(access, form);
        var catalog = new WorkflowActionCatalog([new ConfirmationEmailWorkflowDescriptor(),
            new NotificationEmailWorkflowDescriptor(), new CreateLeadWorkflowDescriptor(), new WebhookWorkflowDescriptor()]);
        var scopes = MultiNodeHost.Get<IScopeProvider>();
        var configurations = new NPocoWorkflowConfigurationStore(scopes, catalog);
        var diagnosticsStore = new NPocoWorkflowDiagnosticsStore(scopes, catalog);
        var grants = new DesignerGrants { View = access, Manage = access };
        var diagnosticsGrant = new DiagnosticsGrant { Access = access };
        var licence = new WorkerEntitlements(pro: false);
        var management = new WorkflowManagement(grants, configurations, licence);
        var diagnostics = new WorkflowDiagnostics(diagnosticsGrant, diagnosticsStore, licence);
        var root = access.SiteRootKey;
        var formId = attempt.FormId;
        var publication = attempt.FormVersionId;
        var email = new WorkflowAction(Guid.NewGuid(), "notification-email", []);
        var lead = new WorkflowAction(Guid.NewGuid(), WorkflowLeadPolicy.Alias, [new("name", form.Fields[0].Id)]);
        var webhook = new WorkflowAction(Guid.NewGuid(), WorkflowWebhookPolicy.Alias, []);
        var free = new WorkflowDefinition([email]);
        var mixed = new WorkflowDefinition([email, lead, webhook]);

        var initial = Success(await management.GetAsync(root, formId, default));
        Assert.True(initial.CanManage);
        Assert.True(initial.PaidActionsRestricted);
        Assert.False(initial.Snapshot.ConfigurationLocked);
        Assert.Equal(new[] { "confirmation-email", "notification-email" }, initial.Snapshot.Providers.Select(p => p.Alias));
        Assert.Equal(FormOperationStatus.Forbidden, (await management.PublishAsync(root, formId, publication, 0, new([lead]), default)).Status);
        Assert.Equal(FormOperationStatus.Forbidden, (await management.PublishAsync(root, formId, publication, 0, new([webhook]), default)).Status);
        var freeVersion = Success(await management.PublishAsync(root, formId, publication, 0, free, default));
        Assert.Equal(1, freeVersion.VersionNumber);
        var accepts = new NPocoSubmissionStore(scopes, catalog);
        var freeReceipt = Assert.IsType<SubmissionReceipt>(accepts.Accept(new(root), attempt).Receipt);
        var freeExecution = AssertQueuedWorkflow(freeReceipt, freeVersion.Id, free);

        licence.Pro = true;
        var paidVersion = Success(await management.PublishAsync(root, formId, publication, 1, mixed, default));
        var paidReceipt = Assert.IsType<SubmissionReceipt>(accepts.Accept(new(root), attempt with { IdempotencyKey = Guid.NewGuid() }).Receipt);
        var paidExecution = AssertQueuedWorkflow(paidReceipt, paidVersion.Id, mixed);
        Assert.Equal(2L, Success(await diagnostics.ListAsync(root, formId, new(), default)).Total);
        Assert.Equal(3, Success(await diagnostics.DetailAsync(root, formId, paidExecution, default)).Steps.Count);

        licence.Pro = false;
        var locked = Success(await management.GetAsync(root, formId, default));
        Assert.False(locked.CanManage);
        Assert.True(locked.PaidActionsRestricted);
        Assert.True(locked.Snapshot.ConfigurationLocked);
        Assert.False(locked.Snapshot.HasCurrentConfiguration);
        Assert.Equal(0, locked.Snapshot.LatestWorkflowVersion);
        Assert.Null(locked.Snapshot.LatestWorkflowFormVersionId);
        Assert.Empty(locked.Snapshot.Definition.Actions);
        var response = WorkflowManagementMapper.Designer(locked);
        Assert.Empty(response.Actions);
        Assert.DoesNotContain(response.Providers, provider => provider.Alias == lead.ProviderAlias || provider.Alias == webhook.ProviderAlias);
        Assert.False(response.LeadAutomationEnabled);
        Assert.False(response.WebhookDeliveryEnabled);
        Assert.Equal(FormOperationStatus.Forbidden, (await management.PublishAsync(root, formId, publication, 0, new([]), default)).Status);
        Assert.Equal(FormOperationStatus.Forbidden, (await management.PublishAsync(root, formId, publication, 2, new([]), default)).Status);
        Assert.Equal(FormOperationStatus.Forbidden, (await management.PublishAsync(root, formId, publication, 2, free, default)).Status);

        var visible = Success(await diagnostics.ListAsync(root, formId, new(PageSize: 1), default));
        Assert.Equal(1L, visible.Total);
        Assert.Equal(freeExecution, Assert.Single(visible.Items).Id);
        Assert.Empty(Success(await diagnostics.ListAsync(root, formId, new(Page: 2, PageSize: 1), default)).Items);
        Assert.Empty(Success(await diagnostics.ListAsync(root, formId, new(ExecutionId: paidExecution), default)).Items);
        Assert.Equal(FormOperationStatus.NotFound, (await diagnostics.DetailAsync(root, formId, paidExecution, default)).Status);
        Assert.Equal("notification-email", Assert.Single(Success(await diagnostics.DetailAsync(root, formId, freeExecution, default)).Steps).ProviderAlias);
        // A partial capability list cannot reveal a mixed version even when advanced actions are enabled.
        foreach (var partial in new WorkflowEntitlementAccess[] { new(true, false, true), new(true, true, false) })
        {
            Assert.Equal(freeExecution, Assert.Single(Success(diagnosticsStore.List(access, formId, new(), partial)).Items).Id);
            Assert.Equal(FormOperationStatus.NotFound, diagnosticsStore.Detail(access, formId, paidExecution, partial).Status);
        }
        Assert.Equal(FormOperationStatus.Forbidden, (await diagnostics.ListAsync(Guid.NewGuid(), formId, new(), default)).Status);
        diagnosticsGrant.Access = null;
        Assert.Equal(FormOperationStatus.Forbidden, (await diagnostics.ListAsync(root, formId, new(), default)).Status);
        diagnosticsGrant.Access = access;
        // A downgrade after the query must discard the previously permitted data.
        licence.Decisions.Enqueue(true);
        licence.Decisions.Enqueue(false);
        Assert.Equal(FormOperationStatus.Forbidden, (await diagnostics.ListAsync(root, formId, new(), default)).Status);
        licence.Decisions.Enqueue(true);
        licence.Decisions.Enqueue(false);
        Assert.Equal(FormOperationStatus.Forbidden, (await management.GetAsync(root, formId, default)).Status);

        licence.Pro = true;
        var renewed = Success(await management.GetAsync(root, formId, default));
        Assert.False(renewed.Snapshot.ConfigurationLocked);
        Assert.Equal(paidVersion.VersionNumber, renewed.Snapshot.LatestWorkflowVersion);
        Assert.Equal(mixed.Actions.Select(action => action.Id), renewed.Snapshot.Definition.Actions.Select(action => action.Id));
        Assert.Equal(2L, Success(await diagnostics.ListAsync(root, formId, new(), default)).Total);
        Assert.Equal(paidExecution, Success(await diagnostics.DetailAsync(root, formId, paidExecution, default)).Execution.Id);
        Assert.Equal(2, ReadSubmissions(formId).Count);

        // Republish the form while expired. The latest paid workflow is still protected even when
        // it belongs to the prior publication; the native form version semantics remain unchanged.
        licence.Pro = false;
        using IServiceScope services = MultiNodeHost.Services.CreateScope();
        var forms = services.ServiceProvider.GetRequiredService<IFormStore>();
        _ = Success(forms.Publish(access, formId, 2));
        var next = Success(forms.GetVersion(access, formId, 2)).Summary.Id;
        Assert.True(Success(await management.GetAsync(root, formId, default)).Snapshot.ConfigurationLocked);
        Assert.Equal(FormOperationStatus.Forbidden, (await management.PublishAsync(root, formId, next, 2, free, default)).Status);
        licence.Pro = true;
        var stale = Success(await management.GetAsync(root, formId, default)).Snapshot;
        Assert.False(stale.ConfigurationLocked);
        Assert.False(stale.HasCurrentConfiguration);
        Assert.Equal(2, stale.LatestWorkflowVersion);
        Assert.Empty(stale.Definition.Actions);
    }
}
