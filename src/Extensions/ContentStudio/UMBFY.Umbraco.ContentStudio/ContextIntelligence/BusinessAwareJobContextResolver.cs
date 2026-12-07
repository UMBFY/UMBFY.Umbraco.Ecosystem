using System.Text.Json;
using UMBFY.Umbraco.ContentStudio.Generation;
using UMBFY.Umbraco.ContentStudio.PagePlanning;
using UMBFY.Umbraco.ContentStudio.Persistence.Dtos;

namespace UMBFY.Umbraco.ContentStudio.ContextIntelligence;

/// <summary>
/// Job-type-aware resolver for frozen business-context manifests.
/// Field-generation jobs store <see cref="ContextIntelligenceJobContext"/> directly;
/// page-plan jobs nest it under <see cref="PagePlanJobContext.Business"/>.
/// Fail closed when a business-aware job cannot reconstruct its required manifest.
/// </summary>
public static class BusinessAwareJobContextResolver
{
    /// <summary>
    /// True when the job or proposal was created with business context enabled.
    /// Does not require the nested manifest to deserialize successfully — callers that
    /// need the manifest must call <see cref="TryResolve"/> / <see cref="ResolveRequired"/>.
    /// </summary>
    public static bool ExpectsBusinessContext(ProposalDto? proposal, GenerationJobDto? job)
    {
        if (proposal is not null
            && string.Equals(
                proposal.PromptTemplateVersion,
                GenerationPromptTemplates.BusinessAwareVersion,
                StringComparison.Ordinal))
        {
            return true;
        }

        bool proposalIsPagePlan = proposal is not null
            && string.Equals(
                proposal.PromptTemplateVersion,
                PagePlanPromptTemplates.Version,
                StringComparison.Ordinal);

        // Orphaned page-plan proposals cannot prove BI was disabled — fail closed.
        if (job is null)
            return proposalIsPagePlan;

        if (string.Equals(
                job.PromptTemplateVersion,
                GenerationPromptTemplates.BusinessAwareVersion,
                StringComparison.Ordinal))
        {
            return true;
        }

        if (IsPagePlanJob(job) || proposalIsPagePlan)
        {
            PagePlanJobContext? envelope = PagePlanJobContextJson.Deserialize(job.JobContextJson);
            // Missing/malformed envelope cannot prove IncludeBusinessContext == false.
            if (envelope is null)
                return true;
            if (envelope.Request.IncludeBusinessContext)
                return true;
            if (envelope.Business is { IncludeBusinessContext: true })
                return true;
            return false;
        }

        ContextIntelligenceJobContext? direct = ContextIntelligenceJobContextJson.Deserialize(job.JobContextJson);
        return direct?.IncludeBusinessContext == true;
    }

    /// <summary>
    /// Attempts to resolve the frozen business context for a job.
    /// Returns false when the job is not business-aware.
    /// Returns true with a null context when the job expects business context but the
    /// manifest is missing or malformed (fail-closed signal for callers).
    /// </summary>
    public static bool TryResolve(
        GenerationJobDto? job,
        out ContextIntelligenceJobContext? context,
        out bool expectsBusinessContext)
    {
        context = null;
        expectsBusinessContext = ExpectsBusinessContext(proposal: null, job);
        if (job is null || !expectsBusinessContext)
            return !expectsBusinessContext;

        if (IsPagePlanJob(job))
        {
            PagePlanJobContext? envelope = PagePlanJobContextJson.Deserialize(job.JobContextJson);
            if (envelope is null)
            {
                context = null;
                return true;
            }

            context = envelope.Business is { IncludeBusinessContext: true }
                ? envelope.Business
                : null;
            return true;
        }

        ContextIntelligenceJobContext? direct = ContextIntelligenceJobContextJson.Deserialize(job.JobContextJson);
        context = direct is { IncludeBusinessContext: true } ? direct : null;
        return true;
    }

    /// <summary>
    /// Resolves the frozen business context when the job expects it.
    /// Returns null when the job is not business-aware.
    /// Returns the context when present; callers must treat a null return alongside
    /// <see cref="ExpectsBusinessContext"/> == true as a fail-closed authorization error.
    /// </summary>
    public static ContextIntelligenceJobContext? ResolveRequired(GenerationJobDto job)
    {
        ArgumentNullException.ThrowIfNull(job);
        _ = TryResolve(job, out ContextIntelligenceJobContext? context, out bool expects);
        if (!expects)
            return null;
        return context;
    }

    public static bool IsPagePlanJob(GenerationJobDto job) =>
        string.Equals(job.JobType, PagePlanJobTypes.PagePlan, StringComparison.Ordinal)
        || string.Equals(job.PromptTemplateVersion, PagePlanPromptTemplates.Version, StringComparison.Ordinal);

    /// <summary>
    /// Prefer this over direct <see cref="ContextIntelligenceJobContextJson.Deserialize"/> when the
    /// caller only needs to know whether a raw JobContextJson payload expects BI.
    /// </summary>
    public static bool JobContextJsonExpectsBusinessContext(string? jobContextJson, string? jobType = null)
    {
        if (string.IsNullOrWhiteSpace(jobContextJson))
            return false;

        if (string.Equals(jobType, PagePlanJobTypes.PagePlan, StringComparison.Ordinal)
            || LooksLikePagePlanEnvelope(jobContextJson))
        {
            PagePlanJobContext? envelope = PagePlanJobContextJson.Deserialize(jobContextJson);
            return envelope?.Request.IncludeBusinessContext == true
                   || envelope?.Business is { IncludeBusinessContext: true };
        }

        return ContextIntelligenceJobContextJson.Deserialize(jobContextJson)?.IncludeBusinessContext == true;
    }

    private static bool LooksLikePagePlanEnvelope(string json)
    {
        try
        {
            using JsonDocument doc = JsonDocument.Parse(json);
            return doc.RootElement.TryGetProperty("request", out _)
                   || doc.RootElement.TryGetProperty("planningCatalogueFingerprint", out _);
        }
        catch (JsonException)
        {
            return false;
        }
    }
}
