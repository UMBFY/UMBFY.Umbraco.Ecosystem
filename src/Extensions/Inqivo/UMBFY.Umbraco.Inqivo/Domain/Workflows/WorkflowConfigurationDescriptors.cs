using UMBFY.Umbraco.Inqivo.Domain.Forms;

namespace UMBFY.Umbraco.Inqivo.Domain.Workflows;

// Declarations only: neither class can execute, access submission values, create a lead, or send email.
// The designer can configure these reserved aliases while all delivery and scheduling remain disabled.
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
