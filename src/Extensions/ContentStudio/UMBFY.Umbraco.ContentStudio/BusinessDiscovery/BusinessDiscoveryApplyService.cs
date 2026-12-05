using UMBFY.Umbraco.ContentStudio.Authorization;
using UMBFY.Umbraco.ContentStudio.BusinessIntelligence;
using UMBFY.Umbraco.ContentStudio.Persistence;
using UMBFY.Umbraco.ContentStudio.Persistence.Dtos;
using Umbraco.Cms.Core.Models.Membership;

namespace UMBFY.Umbraco.ContentStudio.BusinessDiscovery;

public interface IBusinessDiscoveryApplyService
{
    Task<BusinessDiscoveryProposalView> ApplyAcceptedAsync(
        Guid profileId,
        Guid proposalId,
        BusinessDiscoveryApplyRequest request,
        IUser user,
        CancellationToken cancellationToken = default);
}

public sealed class BusinessDiscoveryApplyService : IBusinessDiscoveryApplyService
{
    private readonly IBusinessProfileStore _profiles;
    private readonly IBusinessDiscoveryProposalStore _discovery;
    private readonly IGenerationJobStore _jobs;
    private readonly IKnowledgeExtractionStore _knowledge;
    private readonly IContentStudioAccessService _access;
    private readonly IBusinessWebsiteRootValidator _websiteRoots;
    private readonly IBusinessCultureCatalog _cultures;
    private readonly IBusinessProfileService _profileService;
    private readonly BusinessDiscoveryAuthorizationGuard _authorization;

    public BusinessDiscoveryApplyService(
        IBusinessProfileStore profiles,
        IBusinessDiscoveryProposalStore discovery,
        IGenerationJobStore jobs,
        IKnowledgeExtractionStore knowledge,
        IContentStudioAccessService access,
        IBusinessWebsiteRootValidator websiteRoots,
        IBusinessCultureCatalog cultures,
        IBusinessProfileService profileService,
        BusinessDiscoveryAuthorizationGuard authorization)
    {
        _profiles = profiles ?? throw new ArgumentNullException(nameof(profiles));
        _discovery = discovery ?? throw new ArgumentNullException(nameof(discovery));
        _jobs = jobs ?? throw new ArgumentNullException(nameof(jobs));
        _knowledge = knowledge ?? throw new ArgumentNullException(nameof(knowledge));
        _access = access ?? throw new ArgumentNullException(nameof(access));
        _websiteRoots = websiteRoots ?? throw new ArgumentNullException(nameof(websiteRoots));
        _cultures = cultures ?? throw new ArgumentNullException(nameof(cultures));
        _profileService = profileService ?? throw new ArgumentNullException(nameof(profileService));
        _authorization = authorization ?? throw new ArgumentNullException(nameof(authorization));
    }

    public async Task<BusinessDiscoveryProposalView> ApplyAcceptedAsync(
        Guid profileId,
        Guid proposalId,
        BusinessDiscoveryApplyRequest request,
        IUser user,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(user);

        BusinessDiscoveryProposalDto? proposal = await _discovery.GetAsync(proposalId, cancellationToken).ConfigureAwait(false);
        if (proposal is null || proposal.ProfileId != profileId)
            throw new BusinessDiscoveryNotFoundException();
        if (proposal.Revision != request.ExpectedRevision)
            throw new BusinessDiscoveryConcurrencyException("The proposal was updated. Reload and try again.");

        if (string.Equals(proposal.State, BusinessDiscoveryProposalStates.Applied, StringComparison.Ordinal))
        {
            IReadOnlyList<BusinessDiscoveryItemDto> existingItems =
                await _discovery.ListItemsAsync(proposalId, cancellationToken).ConfigureAwait(false);
            bool hasRemaining = existingItems.Any(i =>
                i.ItemState is BusinessDiscoveryItemStates.Accepted or BusinessDiscoveryItemStates.Edited);
            if (!hasRemaining)
                throw new BusinessDiscoveryValidationException("This discovery proposal has already been applied.");
        }

        if (!BusinessDiscoveryProposalStates.IsReviewable(proposal.State)
            && !string.Equals(proposal.State, BusinessDiscoveryProposalStates.PartiallyAccepted, StringComparison.Ordinal)
            && !string.Equals(proposal.State, BusinessDiscoveryProposalStates.PartiallyApplied, StringComparison.Ordinal))
        {
            throw new BusinessDiscoveryValidationException($"Proposal state '{proposal.State}' cannot be applied.");
        }

        GenerationJobDto? job = await _jobs.GetAsync(proposal.JobId, cancellationToken).ConfigureAwait(false);
        BusinessDiscoveryJobContext? context = BusinessDiscoveryJobContextJson.Deserialize(job?.JobContextJson);
        if (context is null)
            throw new BusinessDiscoveryValidationException("Discovery job context is missing or invalid.");

        string? accessFailure = await _authorization.ValidateProposalAccessAsync(proposal, context, user, cancellationToken)
            .ConfigureAwait(false);
        if (accessFailure is not null)
            throw new BusinessDiscoveryForbiddenException(BusinessDiscoveryFailureCodes.UserMessage(accessFailure));

        if (!await BusinessDiscoveryFreshness.IsFreshAsync(context, _profiles, _knowledge, cancellationToken).ConfigureAwait(false))
            throw new BusinessDiscoveryStaleException("Knowledge sources changed since discovery. Re-run discovery.");

        BusinessProfileDto profileRow = await _profiles.GetProfileAsync(profileId, cancellationToken).ConfigureAwait(false)
            ?? throw new BusinessDiscoveryNotFoundException();
        if (profileRow.Revision != request.ExpectedProfileRevision)
            throw new BusinessDiscoveryConcurrencyException("The business profile was updated. Reload and try again.");
        if (string.Equals(profileRow.Status, BusinessProfileStatus.Archived, StringComparison.Ordinal))
            throw new BusinessDiscoveryValidationException("Archived profiles cannot be updated.");

        string culture = string.IsNullOrWhiteSpace(proposal.Culture)
            ? ContentStudioPersistenceConstants.AllCulturesSentinel
            : proposal.Culture;
        await _cultures.EnsureUserMayAccessCultureAsync(user, culture, cancellationToken).ConfigureAwait(false);

        bool cultureSpecific = !string.Equals(
            culture,
            ContentStudioPersistenceConstants.AllCulturesSentinel,
            StringComparison.Ordinal);

        BusinessDocument business = cultureSpecific
            ? await _profileService.GetEffectiveBusinessAsync(profileId, culture, user, cancellationToken).ConfigureAwait(false)
            : BusinessProfileDocumentSerializer.DeserializeBusiness(profileRow.BusinessDocumentJson);
        BrandDocument brand = cultureSpecific
            ? await _profileService.GetEffectiveBrandAsync(profileId, culture, user, cancellationToken).ConfigureAwait(false)
            : BusinessProfileDocumentSerializer.DeserializeBrand(profileRow.BrandDocumentJson);

        IReadOnlyList<BusinessDiscoveryItemDto> items =
            await _discovery.ListItemsAsync(proposalId, cancellationToken).ConfigureAwait(false);

        int applied = 0;
        int conflicts = 0;
        bool businessChanged = false;
        bool brandChanged = false;

        foreach (BusinessDiscoveryItemDto item in items)
        {
            if (item.ItemState is not (BusinessDiscoveryItemStates.Accepted or BusinessDiscoveryItemStates.Edited))
                continue;

            if (!ValuesMatch(item.CurrentValue, item, business, brand))
            {
                item.ItemState = BusinessDiscoveryItemStates.Conflict;
                item.ReviewStatus = BusinessDiscoveryItemStates.Conflict;
                conflicts++;
                continue;
            }

            string value = item.ProposedValue ?? string.Empty;
            if (!BusinessDiscoveryFieldPathApplier.TryApply(
                    business,
                    brand,
                    item.FieldPath,
                    item.OperationType,
                    value,
                    out _))
            {
                item.ItemState = BusinessDiscoveryItemStates.Failed;
                item.ReviewStatus = BusinessDiscoveryItemStates.Failed;
                continue;
            }

            item.ItemState = BusinessDiscoveryItemStates.Applied;
            item.ReviewStatus = BusinessDiscoveryItemStates.Applied;
            applied++;
            if (item.DocumentKind == BusinessDiscoveryDocumentKinds.Business)
                businessChanged = true;
            else if (item.DocumentKind == BusinessDiscoveryDocumentKinds.Brand)
                brandChanged = true;
        }

        if (applied == 0)
        {
            if (conflicts > 0)
            {
                await PersistPartialBookkeepingAsync(
                        proposal,
                        request.ExpectedRevision,
                        items,
                        BusinessDiscoveryProposalStates.PartiallyApplied,
                        user,
                        applied,
                        cancellationToken)
                    .ConfigureAwait(false);
                throw new BusinessDiscoveryValidationException(
                    "Accepted suggestions could not be applied because the profile changed since review.");
            }

            throw new BusinessDiscoveryValidationException("No accepted suggestions could be applied.");
        }

        int profileRevision = request.ExpectedProfileRevision;
        try
        {
            if (cultureSpecific)
            {
                await _profileService.UpsertCultureOverrideAsync(
                        profileId,
                        new BusinessCultureOverrideWriteRequest
                        {
                            Culture = culture,
                            Business = businessChanged ? business : null,
                            Brand = brandChanged ? brand : null,
                            ExpectedRevision = null,
                        },
                        user,
                        cancellationToken)
                    .ConfigureAwait(false);
            }
            else
            {
                if (businessChanged)
                {
                    BusinessProfileView updated = await _profileService.UpdateAsync(
                            profileId,
                            new BusinessProfileUpdateRequest
                            {
                                DisplayName = profileRow.DisplayName,
                                Status = profileRow.Status,
                                Business = business,
                                ExpectedRevision = profileRevision,
                            },
                            user,
                            cancellationToken)
                        .ConfigureAwait(false);
                    profileRevision = updated.Revision;
                }

                if (brandChanged)
                {
                    BusinessProfileView updated = await _profileService.UpdateBrandAsync(
                            profileId,
                            new BrandDocumentUpdateRequest
                            {
                                Brand = brand,
                                ExpectedRevision = profileRevision,
                            },
                            user,
                            cancellationToken)
                        .ConfigureAwait(false);
                    profileRevision = updated.Revision;
                }
            }
        }
        catch (BusinessProfileValidationException)
        {
            throw new BusinessDiscoveryValidationException(
                BusinessDiscoveryFailureCodes.UserMessage(BusinessDiscoveryFailureCodes.DocumentValidationFailed));
        }
        catch (BusinessProfileForbiddenException)
        {
            throw new BusinessDiscoveryForbiddenException(
                BusinessDiscoveryFailureCodes.UserMessage(BusinessDiscoveryFailureCodes.AuthorizationFailed));
        }
        catch (BusinessProfileConcurrencyException)
        {
            throw new BusinessDiscoveryConcurrencyException("The business profile was updated by another editor. Reload and try again.");
        }

        bool hasRemainingAccepted = items.Any(i =>
            i.ItemState is BusinessDiscoveryItemStates.Accepted or BusinessDiscoveryItemStates.Edited);
        string finalState = hasRemainingAccepted || conflicts > 0
            ? BusinessDiscoveryProposalStates.PartiallyApplied
            : BusinessDiscoveryProposalStates.Applied;

        bool bookkeepingOk = await PersistPartialBookkeepingAsync(
                proposal,
                request.ExpectedRevision,
                items,
                finalState,
                user,
                applied,
                cancellationToken)
            .ConfigureAwait(false);

        if (!bookkeepingOk)
        {
            // Profile mutation succeeded; proposal rows may be inconsistent until reconciled.
            throw new BusinessDiscoveryBookkeepingException(
                "Profile changes were saved but discovery proposal state could not be updated. Reload and reconcile before retrying apply.");
        }

        BusinessDiscoveryProposalDto? refreshed = await _discovery.GetAsync(proposalId, cancellationToken).ConfigureAwait(false);
        if (refreshed is null)
            throw new BusinessDiscoveryNotFoundException();
        IReadOnlyList<BusinessDiscoveryItemDto> refreshedItems =
            await _discovery.ListItemsAsync(proposalId, cancellationToken).ConfigureAwait(false);
        return BusinessDiscoveryViewMapper.ToProposalView(refreshed, refreshedItems, canDecide: true, culture);
    }

    private async Task<bool> PersistPartialBookkeepingAsync(
        BusinessDiscoveryProposalDto proposal,
        int expectedRevision,
        IReadOnlyList<BusinessDiscoveryItemDto> items,
        string newState,
        IUser user,
        int appliedCount,
        CancellationToken cancellationToken)
    {
        var audit = new GenerationJobAuditDto
        {
            Id = Guid.NewGuid(),
            OccurredUtc = DateTime.UtcNow,
            ActorKey = user.Key,
            Action = BusinessDiscoveryAuditActions.Applied,
            JobId = proposal.JobId,
            CorrelationId = proposal.CorrelationId,
            Detail = $"applied={appliedCount};state={newState}",
        };

        return await _discovery.TryApplyDecisionsAsync(
                proposal.Id,
                expectedRevision,
                newState,
                items,
                audit,
                cancellationToken)
            .ConfigureAwait(false);
    }

    private static bool ValuesMatch(
        string? snapshot,
        BusinessDiscoveryItemDto item,
        BusinessDocument business,
        BrandDocument brand)
    {
        if (!BusinessDiscoveryFieldPathApplier.TryGetCurrentValue(business, brand, item.FieldPath, out string? current))
            return false;
        return string.Equals(Normalize(snapshot), Normalize(current), StringComparison.Ordinal);
    }

    private static string? Normalize(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}