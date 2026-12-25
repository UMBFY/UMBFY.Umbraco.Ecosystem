using UMBFY.Umbraco.ContentStudio.Generation;
using UMBFY.Umbraco.ContentStudio.Jobs;
using UMBFY.Umbraco.ContentStudio.PageContent;
using UMBFY.Umbraco.ContentStudio.PagePlanning;
using UMBFY.Umbraco.ContentStudio.Persistence.Dtos;
using UMBFY.Umbraco.ContentStudio.Pictures;
using UMBFY.Umbraco.ContentStudio.Semantics;
using UMBFY.Umbraco.ContentStudio.Translation;

namespace UMBFY.Umbraco.ContentStudio.BusinessDiscovery;

public sealed class DispatchingGenerationJobExecutor : IGenerationJobExecutor
{
    private readonly SchemaDrivenGenerationJobExecutor _schemaDriven;
    private readonly BusinessDiscoveryJobExecutor _businessDiscovery;
    private readonly PagePlanningJobExecutor _pagePlanning;
    private readonly PageContentJobExecutor _pageContent;
    private readonly TranslationJobExecutor _translation;
    private readonly PictureJobExecutor _picture;
    private readonly AiMappingJobExecutor _mapping;

    public DispatchingGenerationJobExecutor(
        SchemaDrivenGenerationJobExecutor schemaDriven,
        BusinessDiscoveryJobExecutor businessDiscovery,
        PagePlanningJobExecutor pagePlanning,
        PageContentJobExecutor pageContent,
        TranslationJobExecutor translation,
        PictureJobExecutor picture,
        AiMappingJobExecutor mapping)
    {
        _schemaDriven = schemaDriven ?? throw new ArgumentNullException(nameof(schemaDriven));
        _businessDiscovery = businessDiscovery ?? throw new ArgumentNullException(nameof(businessDiscovery));
        _pagePlanning = pagePlanning ?? throw new ArgumentNullException(nameof(pagePlanning));
        _pageContent = pageContent ?? throw new ArgumentNullException(nameof(pageContent));
        _translation = translation ?? throw new ArgumentNullException(nameof(translation));
        _picture = picture ?? throw new ArgumentNullException(nameof(picture));
        _mapping = mapping ?? throw new ArgumentNullException(nameof(mapping));
    }

    public Task<GenerationJobExecutionResult> ExecuteAsync(GenerationJobDto job, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(job);
        if (string.Equals(job.JobType, BusinessDiscoveryJobTypes.BusinessDiscovery, StringComparison.Ordinal))
            return _businessDiscovery.ExecuteAsync(job, cancellationToken);
        if (string.Equals(job.JobType, PagePlanJobTypes.PagePlan, StringComparison.Ordinal))
            return _pagePlanning.ExecuteAsync(job, cancellationToken);
        if (string.Equals(job.JobType, PagePlanJobTypes.PageContent, StringComparison.Ordinal))
            return _pageContent.ExecuteAsync(job, cancellationToken);
        if (job.JobType is PagePlanJobTypes.Translation or PagePlanJobTypes.PageText)
            return _translation.ExecuteAsync(job, cancellationToken);
        if (string.Equals(job.JobType, PagePlanJobTypes.Picture, StringComparison.Ordinal))
            return _picture.ExecuteAsync(job, cancellationToken);
        if (string.Equals(job.JobType, PagePlanJobTypes.FieldMapping, StringComparison.Ordinal))
            return _mapping.ExecuteAsync(job, cancellationToken);
        return _schemaDriven.ExecuteAsync(job, cancellationToken);
    }
}