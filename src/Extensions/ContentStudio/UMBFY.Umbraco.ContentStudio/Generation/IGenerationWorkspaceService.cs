using UMBFY.Umbraco.ContentStudio.ContextIntelligence;
using Umbraco.Cms.Core.Models.Membership;

namespace UMBFY.Umbraco.ContentStudio.Generation;

public interface IGenerationWorkspaceService
{
    Task<GenerationReadinessView> GetReadinessAsync(
        Guid contentKey,
        Guid siteRootKey,
        string? culture,
        IUser user,
        CancellationToken cancellationToken = default);

    Task<GenerationPlanPreviewView> PreviewPlanAsync(
        GenerationPlanPreviewRequest request,
        IUser user,
        CancellationToken cancellationToken = default);

    Task<ContextIntelligencePreflightView> ContextPreflightAsync(
        ContextIntelligencePreflightRequest request,
        IUser user,
        CancellationToken cancellationToken = default);
}
