using UMBFY.Umbraco.ContentStudio.ContextIntelligence;
using UMBFY.Umbraco.ContentStudio.Persistence.Dtos;
using UMBFY.Umbraco.ContentStudio.Pictures;

namespace UMBFY.Umbraco.ContentStudio.PagePlanning;

/// <summary>
/// Durable markers that keep page-plan proposals out of generic text-proposal apply/revert,
/// even after the generation job row has been retained away.
/// </summary>
public static class PagePlanApplyIsolation
{
    public const string ApplyBlockedMessage =
        "Page plans, written pages, translations and generated pictures cannot enter generic text-proposal apply/revert paths. Use their own review screen.";

    public static bool IsPagePlanProposal(
        ProposalDto proposal,
        GenerationJobDto? job,
        IEnumerable<ProposalItemDto>? items = null)
    {
        ArgumentNullException.ThrowIfNull(proposal);

        if (job is not null && BusinessAwareJobContextResolver.IsPagePlanJob(job))
            return true;

        // Translations have their own apply, which checks both languages.
        if (job?.JobType == PagePlanJobTypes.Translation || proposal.PromptTemplateVersion == PagePlanPromptTemplates.TranslationVersion)
            return true;

        // A generated picture becomes a media item through its own approval.
        if (job?.JobType == PagePlanJobTypes.Picture || proposal.PromptTemplateVersion == PicturePrompt.Version)
            return true;

        if (PagePlanPromptTemplates.IsPagePlanVersion(proposal.PromptTemplateVersion))
        {
            return true;
        }

        if (items is null)
            return false;

        foreach (ProposalItemDto item in items)
        {
            if (string.Equals(item.Role, PagePlanningJobExecutor.PlanItemRole, StringComparison.Ordinal)
                || string.Equals(item.EditorKind, "PagePlan", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Editorial transmission that maps to the brief-text consent category for page plans.
    /// Objective / audience / page name are transmitted even when Brief is empty.
    /// </summary>
    public static bool RequiresBriefTransmissionCategory(
        PagePlanSubmitRequest request,
        GenerationJobDto job)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(job);

        return !string.IsNullOrWhiteSpace(job.BriefText)
               || !string.IsNullOrWhiteSpace(request.Brief)
               || !string.IsNullOrWhiteSpace(request.PageObjective)
               || !string.IsNullOrWhiteSpace(request.TargetAudience)
               || !string.IsNullOrWhiteSpace(request.PageName);
    }
}
