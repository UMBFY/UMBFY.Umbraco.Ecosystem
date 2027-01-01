using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using UMBFY.Umbraco.Inqivo.Application.Analytics;
using UMBFY.Umbraco.Inqivo.Application.Forms;
using UMBFY.Umbraco.Inqivo.Application.Leads;
using UMBFY.Umbraco.Inqivo.Application.Submissions;
using UMBFY.Umbraco.Inqivo.Application.Workflows;
using UMBFY.Umbraco.Inqivo.Domain.Workflows;
using UMBFY.Umbraco.Inqivo.Licensing;
using UMBFY.Umbraco.Inqivo.Persistence.Analytics;
using UMBFY.Umbraco.Inqivo.Persistence.Forms;
using UMBFY.Umbraco.Inqivo.Persistence.Leads;
using UMBFY.Umbraco.Inqivo.Persistence.Submissions;
using UMBFY.Umbraco.Inqivo.Persistence.Workflows;
using UMBFY.Umbraco.Inqivo.Security;
using UMBFY.Umbraco.Inqivo.PublicForms;
using Umbraco.Cms.Core.Composing;
using Umbraco.Cms.Core.DependencyInjection;
using Umbraco.Cms.Infrastructure.Scoping;

namespace UMBFY.Umbraco.Inqivo.Composers;

/// <summary>Registers the Inqivo foundation and internal Forms services on Umbraco 17 and 18.</summary>
public sealed class InqivoComposer : IComposer
{
    public void Compose(IUmbracoBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.Services.AddInqivoFoundation();
        builder.Services.AddHttpContextAccessor();
        builder.Services.TryAddScoped<IInqivoEntitlements, InqivoEntitlements>();
        builder.Services.TryAddScoped<IFormSiteAccessResolver, FormSiteAccessResolver>();
        builder.Services.TryAddScoped<FormPickerAccessResolver>();
        builder.Services.TryAddScoped<NPocoFormPickerStore>();
        builder.Services.TryAddScoped<IFormStore, NPocoFormStore>();
        builder.Services.TryAddScoped<FormService>();
        // Declarations and execution policy are separate; external delivery requires explicit host opt-in.
        builder.Services.TryAddEnumerable(Microsoft.Extensions.DependencyInjection.ServiceDescriptor.Scoped<IWorkflowActionProvider, ConfirmationEmailWorkflowDescriptor>());
        builder.Services.TryAddEnumerable(Microsoft.Extensions.DependencyInjection.ServiceDescriptor.Scoped<IWorkflowActionProvider, CreateLeadWorkflowDescriptor>());
        builder.Services.TryAddEnumerable(Microsoft.Extensions.DependencyInjection.ServiceDescriptor.Scoped<IWorkflowActionProvider, NotificationEmailWorkflowDescriptor>());
        builder.Services.TryAddEnumerable(Microsoft.Extensions.DependencyInjection.ServiceDescriptor.Scoped<IWorkflowActionProvider, WebhookWorkflowDescriptor>());
        builder.Services.TryAddScoped<IWorkflowWebhookTransport, NativeWorkflowWebhookTransport>();
        builder.Services.TryAddScoped<WorkflowWebhookDelivery>();
        builder.Services.TryAddScoped<IWorkflowEmailTransport, NativeWorkflowEmailTransport>();
        builder.Services.TryAddScoped<WorkflowEmailDelivery>();
        builder.Services.TryAddScoped<WorkflowLeadAutomation>();
        builder.Services.TryAddScoped<WorkflowActionCatalog>();
        builder.Services.TryAddScoped<WorkflowMetadataExecutors>();
        builder.Services.TryAddScoped<NPocoWorkflowExecutionEngine>(services =>
            new(services.GetRequiredService<IScopeProvider>(), services.GetRequiredService<WorkflowActionCatalog>(), TimeProvider.System));
        builder.Services.TryAddScoped<WorkflowProcessorCycle>();
        builder.Services.AddHostedService<WorkflowProcessorHostedService>();
        builder.Services.TryAddScoped<NPocoWorkflowConfigurationStore>();
        builder.Services.TryAddScoped<NPocoLeadStore>();
        builder.Services.TryAddScoped<ILeadAccessResolver, LeadAccessResolver>();
        builder.Services.TryAddScoped<LeadManagement>();
        builder.Services.TryAddScoped<LeadAssigneeDirectory>();
        builder.Services.TryAddScoped<IWorkflowAccessResolver, WorkflowAccessResolver>();
        builder.Services.TryAddScoped<WorkflowManagement>();
        builder.Services.TryAddScoped<IWorkflowDiagnosticsAccessResolver, WorkflowDiagnosticsAccessResolver>();
        builder.Services.TryAddScoped<IWorkflowDiagnosticsStore, NPocoWorkflowDiagnosticsStore>();
        builder.Services.TryAddScoped<WorkflowDiagnostics>();
        builder.Services.TryAddScoped<IAnalyticsStore, NPocoAnalyticsStore>();
        builder.Services.TryAddScoped<InqivoAnalytics>();
        builder.Services.TryAddScoped<ISubmissionStore, NPocoSubmissionStore>();
        builder.Services.TryAddScoped<ISubmissionAccessResolver, SubmissionAccessResolver>();
        builder.Services.TryAddScoped<ISubmissionInboxStore, NPocoSubmissionInboxStore>();
        builder.Services.TryAddScoped<SubmissionInbox>();
        builder.Services.TryAddScoped<ISubmissionExportAccessResolver, SubmissionExportAccessResolver>();
        builder.Services.TryAddScoped<ISubmissionExportStore, NPocoSubmissionInboxStore>();
        builder.Services.TryAddScoped<SubmissionCsvExport>();
        builder.Services.TryAddScoped<ISubmissionDeleteAccessResolver, SubmissionDeleteAccessResolver>();
        builder.Services.TryAddScoped<ISubmissionErasureStore, NPocoSubmissionErasureStore>();
        builder.Services.TryAddScoped<SubmissionErasure>();
        builder.Services.TryAddScoped<IPublicFormReader, NPocoPublicFormReader>();
        builder.Services.TryAddScoped<PublicPageResolver>();
        builder.Services.TryAddSingleton<PublicFormTokens>();
        builder.Services.TryAddSingleton<PublicFormRateGate>();
    }
}
