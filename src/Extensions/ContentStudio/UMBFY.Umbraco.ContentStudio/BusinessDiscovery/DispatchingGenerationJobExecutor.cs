using UMBFY.Umbraco.ContentStudio.Generation;
using UMBFY.Umbraco.ContentStudio.Jobs;
using UMBFY.Umbraco.ContentStudio.Persistence.Dtos;

namespace UMBFY.Umbraco.ContentStudio.BusinessDiscovery;

public sealed class DispatchingGenerationJobExecutor : IGenerationJobExecutor
{
    private readonly SchemaDrivenGenerationJobExecutor _schemaDriven;
    private readonly BusinessDiscoveryJobExecutor _businessDiscovery;

    public DispatchingGenerationJobExecutor(
        SchemaDrivenGenerationJobExecutor schemaDriven,
        BusinessDiscoveryJobExecutor businessDiscovery)
    {
        _schemaDriven = schemaDriven ?? throw new ArgumentNullException(nameof(schemaDriven));
        _businessDiscovery = businessDiscovery ?? throw new ArgumentNullException(nameof(businessDiscovery));
    }

    public Task<GenerationJobExecutionResult> ExecuteAsync(GenerationJobDto job, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(job);
        if (string.Equals(job.JobType, BusinessDiscoveryJobTypes.BusinessDiscovery, StringComparison.Ordinal))
            return _businessDiscovery.ExecuteAsync(job, cancellationToken);
        return _schemaDriven.ExecuteAsync(job, cancellationToken);
    }
}