using UMBFY.Umbraco.Inqivo.Domain.Forms;

namespace UMBFY.Umbraco.Inqivo.Domain.Workflows;

/// <summary>Ordered configuration only. No literal values, destinations, credentials or visitor data.</summary>
internal sealed record WorkflowDefinition(IReadOnlyList<WorkflowAction> Actions);
internal sealed record WorkflowAction(Guid Id, string ProviderAlias, IReadOnlyList<WorkflowFieldBinding> Bindings);
internal sealed record WorkflowFieldBinding(string Name, Guid FieldId);

internal sealed record WorkflowInputSpec(string Name, bool Required, IReadOnlyList<FormFieldKind> AllowedKinds);
internal sealed record WorkflowActionDescriptor(string Alias, IReadOnlyList<WorkflowInputSpec> Inputs);

/// <summary>Internal declarative provider contract. A declaration does not grant execution or external I/O.</summary>
internal interface IWorkflowActionProvider
{
    WorkflowActionDescriptor Descriptor { get; }
}

internal sealed class WorkflowActionCatalog
{
    private readonly Dictionary<string, WorkflowActionDescriptor> descriptors = new(StringComparer.Ordinal);

    public WorkflowActionCatalog(IEnumerable<IWorkflowActionProvider> providers)
    {
        foreach (IWorkflowActionProvider provider in providers)
        {
            WorkflowActionDescriptor descriptor = provider.Descriptor;
            if (descriptor is null || !WorkflowDefinitionCodec.IsAlias(descriptor.Alias)
                || descriptor.Inputs is null || descriptor.Inputs.Count > WorkflowDefinitionCodec.MaxBindings
                || descriptor.Inputs.Any(input => input is null || !WorkflowDefinitionCodec.IsAlias(input.Name)
                    || input.AllowedKinds is null || input.AllowedKinds.Count == 0
                    || input.AllowedKinds.Any(kind => !Enum.IsDefined(kind)))
                || descriptor.Inputs.Select(input => input.Name).Distinct(StringComparer.Ordinal).Count() != descriptor.Inputs.Count)
                throw new InvalidOperationException("Invalid workflow provider descriptor.");

            var snapshot = new WorkflowActionDescriptor(descriptor.Alias,
                descriptor.Inputs.Select(input => input with { AllowedKinds = input.AllowedKinds.ToArray() }).ToArray());
            if (!descriptors.TryAdd(snapshot.Alias, snapshot))
                throw new InvalidOperationException("Duplicate workflow provider alias.");
        }
    }

    public WorkflowActionDescriptor? Find(string alias) => descriptors.GetValueOrDefault(alias);

    public IReadOnlyList<WorkflowActionDescriptor> List() => descriptors.Values.OrderBy(value => value.Alias, StringComparer.Ordinal).ToArray();
}

// Persisted codes; pending remains compatible with every INQ-05B receipt.
internal enum WorkflowRunState
{
    Pending = 0,
    Running = 1,
    Succeeded = 2,
    DeadLettered = 3,
}

internal enum WorkflowFailureCode
{
    Retryable = 1,
    Permanent = 2,
    AttemptsExhausted = 3,
    InvalidStoredDefinition = 4,
    EmailDispatchStarted = 5,
    EmailOutcomeUnknown = 6,
    WebhookDispatchStarted = 7,
    WebhookOutcomeUnknown = 8,
}
