using UMBFY.Umbraco.ContentStudio.ContextIntelligence;
using UMBFY.Umbraco.ContentStudio.Persistence.Dtos;
using UMBFY.Umbraco.ContentStudio.Pictures;
using UMBFY.Umbraco.ContentStudio.Semantics;

namespace UMBFY.Umbraco.ContentStudio.PagePlanning;

/// <summary>
/// Durable markers that keep page-plan proposals out of generic text-proposal apply/revert,
/// even after the generation job row has been retained away.
/// </summary>
public static class PagePlanApplyIsolation
{
    public const string ApplyBlockedMessage =
        "Page plans, written pages, improved pages, translations and generated pictures cannot enter generic text-proposal apply/revert paths. Use their own review screen.";

    public static bool IsPagePlanProposal(
        ProposalDto proposal,
        GenerationJobDto? job,
        IEnumerable<ProposalItemDto>? items = null)
    {
        ArgumentNullException.ThrowIfNull(proposal);

        if (job is not null && BusinessAwareJobContextResolver.IsPagePlanJob(job))
            return true;

        // Translations and improved pages have their own apply, which puts each text back where it was found.
        if (job?.JobType is PagePlanJobTypes.Translation or PagePlanJobTypes.PageText
            || proposal.PromptTemplateVersion is PagePlanPromptTemplates.TranslationVersion or PagePlanPromptTemplates.PageTextVersion)
            return true;

        // Field choices are in use as soon as they are stored; each one is changed or undone on its own.
        if (job?.JobType == PagePlanJobTypes.FieldMapping || proposal.PromptTemplateVersion == AiMappingPrompt.Version)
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
    /// The review screen a proposal belongs to: a <see cref="PagePlanJobTypes"/> value, or null for a text proposal.
    /// The prompt version answers when retention has already removed the job row.
    /// </summary>
    public static string? ReviewKind(ProposalDto proposal, GenerationJobDto? job, IEnumerable<ProposalItemDto>? items = null)
    {
        ArgumentNullException.ThrowIfNull(proposal);

        if (!IsPagePlanProposal(proposal, job, items))
            return null;
        if (job?.JobType is PagePlanJobTypes.PageContent or PagePlanJobTypes.Translation or PagePlanJobTypes.PageText or PagePlanJobTypes.Picture
            or PagePlanJobTypes.FieldMapping)
            return job.JobType;

        string version = proposal.PromptTemplateVersion ?? string.Empty;
        return version.StartsWith("page-content-v", StringComparison.Ordinal) ? PagePlanJobTypes.PageContent
            : version == PagePlanPromptTemplates.TranslationVersion ? PagePlanJobTypes.Translation
            : version == PagePlanPromptTemplates.PageTextVersion ? PagePlanJobTypes.PageText
            : version == PicturePrompt.Version ? PagePlanJobTypes.Picture
            : version == AiMappingPrompt.Version ? PagePlanJobTypes.FieldMapping
            : PagePlanJobTypes.PagePlan;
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
