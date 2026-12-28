using System.Text.Json;
using Microsoft.Extensions.Logging;
using UMBFY.Umbraco.ContentStudio.Ai.Consent;
using UMBFY.Umbraco.ContentStudio.Authorization;
using UMBFY.Umbraco.ContentStudio.BusinessIntelligence;
using UMBFY.Umbraco.ContentStudio.ContextIntelligence;
using UMBFY.Umbraco.ContentStudio.Jobs;
using UMBFY.Umbraco.ContentStudio.Persistence;
using UMBFY.Umbraco.ContentStudio.Persistence.Dtos;
using Umbraco.Cms.Core.Models.Membership;

namespace UMBFY.Umbraco.ContentStudio.BusinessDiscovery;

public sealed class BusinessDiscoveryAuthorizationGuard
{
    private readonly IBusinessProfileStore _profiles;
    private readonly IContentStudioAccessService _access;
    private readonly IBusinessCultureCatalog _cultures;
    private readonly IBusinessWebsiteRootValidator _websiteRoots;
    private readonly IBusinessKnowledgeContentValidator _knowledgeContent;
    private readonly IAiTransmissionConsentService _consent;
    private readonly IAiConnectionStore _connections;
    private readonly ILogger<BusinessDiscoveryAuthorizationGuard> _logger;

    public BusinessDiscoveryAuthorizationGuard(
        IBusinessProfileStore profiles,
        IContentStudioAccessService access,
        IBusinessCultureCatalog cultures,
        IBusinessWebsiteRootValidator websiteRoots,
        IBusinessKnowledgeContentValidator knowledgeContent,
        IAiTransmissionConsentService consent,
        IAiConnectionStore connections,
        ILogger<BusinessDiscoveryAuthorizationGuard> logger)
    {
        _profiles = profiles ?? throw new ArgumentNullException(nameof(profiles));
        _access = access ?? throw new ArgumentNullException(nameof(access));
        _cultures = cultures ?? throw new ArgumentNullException(nameof(cultures));
        _websiteRoots = websiteRoots ?? throw new ArgumentNullException(nameof(websiteRoots));
        _knowledgeContent = knowledgeContent ?? throw new ArgumentNullException(nameof(knowledgeContent));
        _consent = consent ?? throw new ArgumentNullException(nameof(consent));
        _connections = connections ?? throw new ArgumentNullException(nameof(connections));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    /// <summary>
    /// Read/review/apply authorization for the <em>current</em> viewer against transmitted BI context.
    /// Does not require outbound provider consent or Update on the target document.
    /// </summary>
    public async Task<string?> ValidateContextIntelligenceProposalAccessAsync(
        GenerationJobDto job,
        ContextIntelligenceJobContext context,
        IUser user,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(job);
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(user);

        try
        {
            return await ValidateContextIntelligenceIdentityAsync(
                    job,
                    context,
                    user,
                    requireUpdateOnTarget: false,
                    cancellationToken)
                .ConfigureAwait(false);
        }
        catch (Exception)
        {
            _logger.LogWarning(
                "Context intelligence proposal authorization failed for job {JobId} ({Code}).",
                job.Id,
                BusinessDiscoveryFailureCodes.AuthorizationUnavailable);
            return BusinessDiscoveryFailureCodes.AuthorizationUnavailable;
        }
    }

    /// <summary>Returns a failure code, or null when business-aware generation may proceed (outbound path).</summary>
    public async Task<string?> ValidateContextIntelligenceExecutionAsync(
        GenerationJobDto job,
        ContextIntelligenceJobContext context,
        IUser user,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(job);
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(user);

        try
        {
            string? identityFailure = await ValidateContextIntelligenceIdentityAsync(
                    job,
                    context,
                    user,
                    requireUpdateOnTarget: true,
                    cancellationToken)
                .ConfigureAwait(false);
            if (identityFailure is not null)
                return identityFailure;

            bool includeBrief = !string.IsNullOrWhiteSpace(job.BriefText);
            return await ValidateConsentCategoriesAsync(job, includeBusinessKnowledge: true, includeBrief, cancellationToken)
                .ConfigureAwait(false);
        }
        catch (Exception)
        {
            _logger.LogWarning(
                "Context intelligence execution authorization failed for job {JobId} ({Code}).",
                job.Id,
                BusinessDiscoveryFailureCodes.AuthorizationUnavailable);
            return BusinessDiscoveryFailureCodes.AuthorizationUnavailable;
        }
    }

    private async Task<string?> ValidateContextIntelligenceIdentityAsync(
        GenerationJobDto job,
        ContextIntelligenceJobContext context,
        IUser user,
        bool requireUpdateOnTarget,
        CancellationToken cancellationToken)
    {
        BusinessProfileDto? profile = await _profiles.GetProfileAsync(context.ProfileId, cancellationToken).ConfigureAwait(false);
        if (profile is null)
            return BusinessDiscoveryFailureCodes.ProfileMissing;
        if (string.Equals(profile.Status, BusinessProfileStatus.Archived, StringComparison.Ordinal))
            return BusinessDiscoveryFailureCodes.ProfileArchived;
        if (!BusinessProfileStatus.IsEligibleForAiContext(profile.Status))
            return BusinessDiscoveryFailureCodes.ProfileNotEligible;

        BusinessSiteAssignmentDto? assignment =
            await _profiles.GetAssignmentBySiteAsync(job.SiteRootKey, cancellationToken).ConfigureAwait(false);
        if (assignment is null || assignment.ProfileId != context.ProfileId)
            return BusinessDiscoveryFailureCodes.WebsiteUnassigned;

        try
        {
            await _websiteRoots.EnsureWebsiteRootAsync(job.SiteRootKey, cancellationToken).ConfigureAwait(false);
        }
        catch (BusinessProfileValidationException)
        {
            return BusinessDiscoveryFailureCodes.WebsiteRootInvalid;
        }

        if (!await _access.CanBrowseAsync(user, job.SiteRootKey, cancellationToken).ConfigureAwait(false))
            return BusinessDiscoveryFailureCodes.BrowseDenied;
        if (requireUpdateOnTarget
            && !await _access.CanUpdateAsync(user, job.ContentKey, cancellationToken).ConfigureAwait(false))
        {
            return BusinessDiscoveryFailureCodes.BrowseDenied;
        }

        string culture = ResolveGenerationCulture(job, context);
        try
        {
            if (!string.Equals(culture, ContentStudioPersistenceConstants.AllCulturesSentinel, StringComparison.Ordinal))
            {
                await _cultures.NormalizeConfiguredCultureAsync(culture, cancellationToken).ConfigureAwait(false);
            }

            await _cultures.EnsureUserMayAccessCultureAsync(user, culture, cancellationToken).ConfigureAwait(false);
        }
        catch (BusinessProfileServiceException)
        {
            return BusinessDiscoveryFailureCodes.CultureUnauthorized;
        }

        return await ValidateContextKnowledgeSourcesAsync(context, user, cancellationToken).ConfigureAwait(false);
    }

    private static string ResolveGenerationCulture(GenerationJobDto job, ContextIntelligenceJobContext context)
    {
        if (!string.IsNullOrWhiteSpace(context.Culture))
            return context.Culture.Trim();
        if (!string.IsNullOrWhiteSpace(job.Culture))
            return job.Culture.Trim();
        return ContentStudioPersistenceConstants.AllCulturesSentinel;
    }

    /// <summary>Validate BI guard at job enqueue when business context is requested.</summary>
    public Task<string?> ValidateContextIntelligenceSubmitAsync(
        GenerationJobSubmitRequest request,
        ContextIntelligenceJobContext context,
        IUser user,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(user);

        var job = new GenerationJobDto
        {
            Id = Guid.Empty,
            SiteRootKey = request.SiteRootKey,
            ContentKey = request.ContentKey,
            Culture = request.Culture?.Trim() ?? ContentStudioPersistenceConstants.AllCulturesSentinel,
            ProviderConnectionId = request.ProviderConnectionId,
            BriefText = request.Brief ?? string.Empty,
            JobContextJson = ContextIntelligenceJobContextJson.Serialize(context),
        };
        return ValidateContextIntelligenceExecutionAsync(job, context, user, cancellationToken);
    }

    /// <summary>Returns a failure code, or null when execution may proceed.</summary>
    public async Task<string?> ValidateExecutionAsync(
        GenerationJobDto job,
        BusinessDiscoveryJobContext context,
        IUser requester,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(job);
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(requester);

        try
        {
            string? baseFailure = await ValidateSiteAndProfileAsync(job, context, requester, cancellationToken)
                .ConfigureAwait(false);
            if (baseFailure is not null)
                return baseFailure;

            string? sourcesFailure = await ValidateKnowledgeSourcesAsync(context, requester, cancellationToken)
                .ConfigureAwait(false);
            if (sourcesFailure is not null)
                return sourcesFailure;

            return await ValidateConsentCategoriesAsync(job, includeBusinessKnowledge: true, includeBrief: false, cancellationToken)
                .ConfigureAwait(false);
        }
        catch (Exception)
        {
            _logger.LogWarning(
                "Business discovery execution authorization failed for job {JobId} ({Code}).",
                job.Id,
                BusinessDiscoveryFailureCodes.AuthorizationUnavailable);
            return BusinessDiscoveryFailureCodes.AuthorizationUnavailable;
        }
    }

    public async Task<string?> ValidateProposalAccessAsync(
        BusinessDiscoveryProposalDto proposal,
        BusinessDiscoveryJobContext? context,
        IUser user,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(proposal);
        ArgumentNullException.ThrowIfNull(user);

        try
        {
            await _websiteRoots.EnsureWebsiteRootAsync(proposal.SiteRootKey, cancellationToken).ConfigureAwait(false);
            if (!await _access.CanBrowseAsync(user, proposal.SiteRootKey, cancellationToken).ConfigureAwait(false))
                return BusinessDiscoveryFailureCodes.BrowseDenied;

            string culture = string.IsNullOrWhiteSpace(proposal.Culture)
                ? ContentStudioPersistenceConstants.AllCulturesSentinel
                : proposal.Culture;
            try
            {
                await _cultures.EnsureUserMayAccessCultureAsync(user, culture, cancellationToken).ConfigureAwait(false);
            }
            catch (BusinessProfileServiceException)
            {
                return BusinessDiscoveryFailureCodes.CultureUnauthorized;
            }

            if (context is null)
                return null;

            return await ValidateKnowledgeSourcesAsync(context, user, cancellationToken).ConfigureAwait(false);
        }
        catch (BusinessProfileValidationException)
        {
            return BusinessDiscoveryFailureCodes.WebsiteRootInvalid;
        }
        catch (Exception)
        {
            return BusinessDiscoveryFailureCodes.AuthorizationUnavailable;
        }
    }

    private async Task<string?> ValidateSiteAndProfileAsync(
        GenerationJobDto job,
        BusinessDiscoveryJobContext context,
        IUser user,
        CancellationToken cancellationToken)
    {
        BusinessProfileDto? profile = await _profiles.GetProfileAsync(context.ProfileId, cancellationToken).ConfigureAwait(false);
        if (profile is null)
            return BusinessDiscoveryFailureCodes.ProfileMissing;
        if (string.Equals(profile.Status, BusinessProfileStatus.Archived, StringComparison.Ordinal))
            return BusinessDiscoveryFailureCodes.ProfileArchived;
        if (!string.Equals(profile.Status, BusinessProfileStatus.Active, StringComparison.Ordinal)
            && !string.Equals(profile.Status, BusinessProfileStatus.Draft, StringComparison.Ordinal))
        {
            return BusinessDiscoveryFailureCodes.ProfileNotEligible;
        }

        BusinessSiteAssignmentDto? assignment =
            await _profiles.GetAssignmentBySiteAsync(job.SiteRootKey, cancellationToken).ConfigureAwait(false);
        if (assignment is null || assignment.ProfileId != context.ProfileId)
            return BusinessDiscoveryFailureCodes.WebsiteUnassigned;

        try
        {
            await _websiteRoots.EnsureWebsiteRootAsync(job.SiteRootKey, cancellationToken).ConfigureAwait(false);
        }
        catch (BusinessProfileValidationException)
        {
            return BusinessDiscoveryFailureCodes.WebsiteRootInvalid;
        }

        if (!await _access.CanBrowseAsync(user, job.SiteRootKey, cancellationToken).ConfigureAwait(false))
            return BusinessDiscoveryFailureCodes.BrowseDenied;

        string culture = string.IsNullOrWhiteSpace(job.Culture)
            ? ContentStudioPersistenceConstants.AllCulturesSentinel
            : job.Culture;
        try
        {
            if (!string.Equals(culture, ContentStudioPersistenceConstants.AllCulturesSentinel, StringComparison.Ordinal))
            {
                await _cultures.NormalizeConfiguredCultureAsync(culture, cancellationToken).ConfigureAwait(false);
            }

            await _cultures.EnsureUserMayAccessCultureAsync(user, culture, cancellationToken).ConfigureAwait(false);
        }
        catch (BusinessProfileServiceException)
        {
            return BusinessDiscoveryFailureCodes.CultureUnauthorized;
        }

        return null;
    }

    private async Task<string?> ValidateContextKnowledgeSourcesAsync(
        ContextIntelligenceJobContext context,
        IUser user,
        CancellationToken cancellationToken)
    {
        IReadOnlyList<KnowledgeSourceDto> all =
            await _profiles.ListKnowledgeSourcesAsync(context.ProfileId, cancellationToken).ConfigureAwait(false);
        var byId = all.ToDictionary(s => s.Id);
        HashSet<Guid> excluded = context.ExcludedKnowledgeSourceIds.ToHashSet();
        IReadOnlyList<Guid> sourceIds = context.AuthorizedKnowledgeSourceIds.Length > 0
            ? context.AuthorizedKnowledgeSourceIds
            : context.KnowledgeSourceIds.Concat(context.ManualKnowledgeSourceIds).Distinct().ToArray();
        foreach (Guid sourceId in sourceIds)
        {
            if (excluded.Contains(sourceId))
                return BusinessDiscoveryFailureCodes.SourceMissing;
            if (!byId.TryGetValue(sourceId, out KnowledgeSourceDto? source))
                return BusinessDiscoveryFailureCodes.SourceMissing;

            if (!await _access.CanBrowseAsync(user, source.SiteRootKey, cancellationToken).ConfigureAwait(false))
                return BusinessDiscoveryFailureCodes.BrowseDenied;

            if (source.ContentKey != Guid.Empty)
            {
                try
                {
                    await _knowledgeContent.EnsureContentScopedToSiteAsync(
                            user,
                            source.ContentKey,
                            source.SiteRootKey,
                            source.Culture,
                            cancellationToken)
                        .ConfigureAwait(false);
                }
                catch (BusinessProfileServiceException)
                {
                    return BusinessDiscoveryFailureCodes.SourceInaccessible;
                }
            }
        }

        return null;
    }

    private async Task<string?> ValidateKnowledgeSourcesAsync(
        BusinessDiscoveryJobContext context,
        IUser user,
        CancellationToken cancellationToken)
    {
        IReadOnlyList<KnowledgeSourceDto> all =
            await _profiles.ListKnowledgeSourcesAsync(context.ProfileId, cancellationToken).ConfigureAwait(false);
        var byId = all.ToDictionary(s => s.Id);
        foreach (Guid sourceId in context.SourceIds.Concat(context.ManualSourceIds).Distinct())
        {
            if (!byId.TryGetValue(sourceId, out KnowledgeSourceDto? source))
                return BusinessDiscoveryFailureCodes.SourceMissing;

            if (!await _access.CanBrowseAsync(user, source.SiteRootKey, cancellationToken).ConfigureAwait(false))
                return BusinessDiscoveryFailureCodes.BrowseDenied;

            if (source.ContentKey != Guid.Empty)
            {
                try
                {
                    await _knowledgeContent.EnsureContentScopedToSiteAsync(
                            user,
                            source.ContentKey,
                            source.SiteRootKey,
                            source.Culture,
                            cancellationToken)
                        .ConfigureAwait(false);
                }
                catch (BusinessProfileServiceException)
                {
                    return BusinessDiscoveryFailureCodes.SourceInaccessible;
                }
            }
        }

        return null;
    }

    /// <summary>
    /// Enforces applicable transmission consent categories for outbound provider work.
    /// Used by page planning for both business-aware and non-business-aware plans.
    /// </summary>
    public Task<string?> ValidateTransmissionConsentAsync(
        GenerationJobDto job,
        bool includeBusinessKnowledge,
        bool includeBrief,
        CancellationToken cancellationToken = default) =>
        ValidateConsentCategoriesAsync(job, includeBusinessKnowledge, includeBrief, cancellationToken);

    /// <summary>Whether the connection may receive one more kind of data, such as the whole text of a page.</summary>
    public async Task<bool> HasConsentForAsync(GenerationJobDto job, string category, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(job);
        return await _consent.HasValidConsentAsync(job.ProviderConnectionId, job.SiteRootKey, cancellationToken).ConfigureAwait(false)
               && await ActiveConsentAsync(job, cancellationToken).ConfigureAwait(false) is { } row
               && ParseCategories(row.DataCategoriesJson).Contains(category, StringComparer.Ordinal);
    }

    /// <summary>Why the text of a page, and the editor's request with it, may not be sent. Null when it may.</summary>
    public async Task<string?> PageTextRefusalAsync(GenerationJobDto job, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(job);
        if (!await HasConsentForAsync(job, AiConsentDataCategory.PageText, cancellationToken).ConfigureAwait(false))
            return "The AI connection may not receive the full text of a page. Grant consent for page text under AI connections first.";
        return !string.IsNullOrWhiteSpace(job.BriefText)
               && await ValidateTransmissionConsentAsync(job, includeBusinessKnowledge: false, includeBrief: true, cancellationToken).ConfigureAwait(false) is { } code
            ? BusinessDiscoveryFailureCodes.UserMessage(code)
            : null;
    }

    private async Task<AiConsentDto?> ActiveConsentAsync(GenerationJobDto job, CancellationToken cancellationToken) =>
        await _connections
            .GetActiveConsentAsync(job.ProviderConnectionId, job.SiteRootKey, cancellationToken)
            .ConfigureAwait(false)
        ?? await _connections
            .GetActiveConsentAsync(
                job.ProviderConnectionId,
                ContentStudioPersistenceConstants.InstallationWideSentinel,
                cancellationToken)
            .ConfigureAwait(false);

    private async Task<string?> ValidateConsentCategoriesAsync(
        GenerationJobDto job,
        bool includeBusinessKnowledge,
        bool includeBrief,
        CancellationToken cancellationToken)
    {
        if (!await _consent.HasValidConsentAsync(job.ProviderConnectionId, job.SiteRootKey, cancellationToken)
                .ConfigureAwait(false))
        {
            return BusinessDiscoveryFailureCodes.ConsentRequired;
        }

        AiConsentDto? row = await ActiveConsentAsync(job, cancellationToken).ConfigureAwait(false);
        if (row is null)
            return BusinessDiscoveryFailureCodes.ConsentRequired;

        IReadOnlyList<string> categories = ParseCategories(row.DataCategoriesJson);
        if (!categories.Contains(AiConsentDataCategory.MappedTextFields, StringComparer.Ordinal))
            return BusinessDiscoveryFailureCodes.ConsentCategoryMissing;
        if (includeBrief && !categories.Contains(AiConsentDataCategory.BriefText, StringComparer.Ordinal))
            return BusinessDiscoveryFailureCodes.ConsentCategoryMissing;
        if (includeBusinessKnowledge
            && !categories.Contains(AiConsentDataCategory.BusinessKnowledgeText, StringComparer.Ordinal))
        {
            return BusinessDiscoveryFailureCodes.ConsentCategoryMissing;
        }

        return null;
    }

    private static IReadOnlyList<string> ParseCategories(string json)
    {
        try
        {
            return JsonSerializer.Deserialize<string[]>(json) ?? [];
        }
        catch (JsonException)
        {
            return [];
        }
    }
}