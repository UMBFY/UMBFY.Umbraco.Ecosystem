using UMBFY.Umbraco.Inqivo.Domain.Forms;

namespace UMBFY.Umbraco.Inqivo.Domain.Workflows;

// Declarative validation only; delivery requires a separate host-owned executable policy.
internal sealed class ConfirmationEmailWorkflowDescriptor : IWorkflowActionProvider
{
    public WorkflowActionDescriptor Descriptor => new("confirmation-email",
    [
        new("recipient", true, [FormFieldKind.Email]),
        new("name", false, [FormFieldKind.ShortText]),
    ]);
}

internal sealed class CreateLeadWorkflowDescriptor : IWorkflowActionProvider
{
    public WorkflowActionDescriptor Descriptor => new("create-lead",
    [
        new("name", true, [FormFieldKind.ShortText]),
        new("email", false, [FormFieldKind.Email]),
        new("telephone", false, [FormFieldKind.Telephone]),
        new("message", false, [FormFieldKind.LongText]),
    ]);
}

internal sealed class NotificationEmailWorkflowDescriptor : IWorkflowActionProvider
{
    public WorkflowActionDescriptor Descriptor => new("notification-email", []);
}

internal sealed class WebhookWorkflowDescriptor : IWorkflowActionProvider
{
    public WorkflowActionDescriptor Descriptor => new(WorkflowWebhookPolicy.Alias, []);
}
