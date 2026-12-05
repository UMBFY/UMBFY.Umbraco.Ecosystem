using UMBFY.Umbraco.ContentStudio.ContextIntelligence;
using UMBFY.Umbraco.ContentStudio.Generation;
using Umbraco.Cms.Core.Models.Membership;

namespace UMBFY.Umbraco.ContentStudio.Tests.Helpers;

internal sealed class NullContextIntelligenceAssembler : IContextIntelligenceAssembler
{
    public Task<ContextIntelligenceBundle> AssembleAsync(
        ContextIntelligenceRequest request,
        bool includeBusinessContext,
        IUser user,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(new ContextIntelligenceBundle
        {
            Included = false,
            Segments = [],
            Manifest = new ContextIntelligenceManifest
            {
                KnowledgeItemFingerprints = new Dictionary<Guid, string>(),
                SourceFingerprints = new Dictionary<Guid, string>(),
                ManualSourceRevisions = new Dictionary<Guid, int>(),
            },
            Selection = new ContextIntelligenceSelection(),
            TotalChars = 0,
        });

    public Task<ContextIntelligenceBundle?> AssembleFromJobContextAsync(
        ContextIntelligenceJobContext jobContext,
        GenerationPlan plan,
        IUser user,
        CancellationToken cancellationToken = default) =>
        Task.FromResult<ContextIntelligenceBundle?>(null);

    public Task<ContextIntelligencePreflightView> PreflightAsync(
        ContextIntelligencePreflightRequest request,
        GenerationPlan? plan,
        IUser user,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(new ContextIntelligencePreflightView
        {
            BusinessContextAvailable = false,
            BusinessContextRequested = request.IncludeBusinessContext,
            SiteRootKey = request.SiteRootKey,
            Culture = request.Culture ?? string.Empty,
            BrandGuidelinesIncluded = false,
            SelectedKnowledge = [],
            ExcludedSources = [],
            GenerationObjective = GenerationObjectives.ImproveExisting,
            DataTransmissionCategories = [],
            ConsentRecorded = false,
            ConsentIncludesBusinessKnowledge = false,
            RequiresConsentAcknowledgement = false,
            EstimatedContextChars = 0,
            EstimatedTokens = 0,
        });
}

internal sealed class StubGenerationContentReaderForJobs(GenerationContentSnapshot? snapshot) : IGenerationContentReader
{
    public Task<GenerationContentSnapshot?> GetAsync(Guid contentKey, string? culture, CancellationToken cancellationToken = default) =>
        Task.FromResult(snapshot);
}