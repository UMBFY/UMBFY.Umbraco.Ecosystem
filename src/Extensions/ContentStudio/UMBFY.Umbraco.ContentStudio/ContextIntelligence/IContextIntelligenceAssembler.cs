using UMBFY.Umbraco.ContentStudio.Generation;
using Umbraco.Cms.Core.Models.Membership;

namespace UMBFY.Umbraco.ContentStudio.ContextIntelligence;

public interface IContextIntelligenceAssembler
{
    /// <summary>
    /// Resolves business context when the caller opted in and an Active profile is assigned.
    /// Returns <see cref="ContextIntelligenceBundle.Included"/> false when BI is unavailable (legacy path unchanged).
    /// </summary>
    Task<ContextIntelligenceBundle> AssembleAsync(
        ContextIntelligenceRequest request,
        bool includeBusinessContext,
        IUser user,
        CancellationToken cancellationToken = default);

    Task<ContextIntelligencePreflightView> PreflightAsync(
        ContextIntelligencePreflightRequest request,
        GenerationPlan? plan,
        IUser user,
        CancellationToken cancellationToken = default);

    /// <summary>Builds untrusted segments from a persisted job context (executor path).</summary>
    Task<ContextIntelligenceBundle?> AssembleFromJobContextAsync(
        ContextIntelligenceJobContext jobContext,
        GenerationPlan plan,
        IUser user,
        CancellationToken cancellationToken = default);
}