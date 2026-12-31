using UMBFY.Umbraco.Inqivo.Domain.Workflows;

namespace UMBFY.Umbraco.Inqivo.Persistence.Workflows;

/// <summary>Package-internal only. The existing metadata checkpoint transaction is not an
/// external delivery boundary. Implementations must be pure, synchronous and fast, with
/// no visitor values, I/O or side effects. No implementation ships in INQ-08C.</summary>
internal interface IWorkflowMetadataExecutor
{
    string ProviderAlias { get; }
    WorkflowStepOutcome Execute(WorkflowStepContext context);
}

/// <summary>Immutable per-scope dispatch snapshot. Configuration declarations alone are not executable.</summary>
internal sealed class WorkflowMetadataExecutors
{
    private readonly Dictionary<string, IWorkflowMetadataExecutor> executors = new(StringComparer.Ordinal);

    public WorkflowMetadataExecutors(WorkflowActionCatalog catalog, IEnumerable<IWorkflowMetadataExecutor> implementations)
    {
        foreach (IWorkflowMetadataExecutor implementation in implementations)
        {
            string alias = implementation.ProviderAlias;
            if (!WorkflowDefinitionCodec.IsAlias(alias) || catalog.Find(alias) is null || !executors.TryAdd(alias, implementation))
                throw new InvalidOperationException("Invalid or duplicate workflow metadata executor registration.");
        }
    }

    public bool HasAny => executors.Count != 0;

    public bool CanExecute(string alias) => executors.ContainsKey(alias);

    public WorkflowStepOutcome Execute(WorkflowStepContext context) =>
        executors.TryGetValue(context.ProviderAlias, out IWorkflowMetadataExecutor? executor)
            ? executor.Execute(context)
            : throw new InvalidOperationException("Workflow metadata executor unavailable.");
}
