using System.Text.Json;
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
    private readonly IContentStudioAccessService _access;
    private readonly IBusinessWebsiteRootValidator _websiteRoots;
    private readonly IBusinessCultureCatalog _cultures;

    public BusinessDiscoveryApplyService(
        IBusinessProfileStore profiles,
        IBusinessDiscoveryProposalStore discovery,
        IGenerationJobStore jobs,
        IContentStudioAccessService access,
        IBusinessWebsiteRootValidator websiteRoots,
        IBusinessCultureCatalog cultures)
    {
        _profiles = profiles ?? throw new ArgumentNullException(nameof(profiles));
        _discovery = discovery ?? throw new ArgumentNullException(nameof(discovery));
        _jobs = jobs ?? throw new ArgumentNullException(nameof(jobs));
        _access = access ?? throw new ArgumentNullException(nameof(access));
        _websiteRoots = websiteRoots ?? throw new ArgumentNullException(nameof(websiteRoots));
        _cultures = cultures ?? throw new ArgumentNullException(nameof(cultures));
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

        if (!BusinessDiscoveryProposalStates.IsReviewable(proposal.State)
            && !string.Equals(proposal.State, BusinessDiscoveryProposalStates.PartiallyAccepted, StringComparison.Ordinal))
        {
            throw new BusinessDiscoveryValidationException($"Proposal state '{proposal.State}' cannot be applied.");
        }

        await _websiteRoots.EnsureWebsiteRootAsync(proposal.SiteRootKey, cancellationToken).ConfigureAwait(false);
        if (!await _access.CanBrowseAsync(user, proposal.SiteRootKey, cancellationToken).ConfigureAwait(false))
            throw new BusinessDiscoveryForbiddenException("Browse permission is required on the website root.");

        BusinessSiteAssignmentDto? assignment =
            await _profiles.GetAssignmentBySiteAsync(proposal.SiteRootKey, cancellationToken).ConfigureAwait(false);
        if (assignment is null || assignment.ProfileId != profileId)
            throw new BusinessDiscoveryValidationException("Profile is not assigned to the site.");

        BusinessProfileDto profile = await _profiles.GetProfileAsync(profileId, cancellationToken).ConfigureAwait(false)
            ?? throw new BusinessDiscoveryNotFoundException();
        if (profile.Revision != request.ExpectedProfileRevision)
            throw new BusinessDiscoveryConcurrencyException("The business profile was updated. Reload and try again.");
        if (string.Equals(profile.Status, BusinessProfileStatus.Archived, StringComparison.Ordinal))
            throw new BusinessDiscoveryValidationException("Archived profiles cannot be updated.");

        GenerationJobDto? job = await _jobs.GetAsync(proposal.JobId, cancellationToken).ConfigureAwait(false);
        BusinessDiscoveryJobContext? context = ParseContext(job?.JobContextJson);
        if (context is not null && !await FingerprintsFreshAsync(context, cancellationToken).ConfigureAwait(false))
            throw new BusinessDiscoveryStaleException("Knowledge sources changed since discovery. Re-run discovery.");

        string culture = string.IsNullOrWhiteSpace(proposal.Culture)
            ? ContentStudioPersistenceConstants.AllCulturesSentinel
            : proposal.Culture;
        await _cultures.EnsureUserMayAccessCultureAsync(user, culture, cancellationToken).ConfigureAwait(false);

        BusinessDocument business = BusinessProfileDocumentSerializer.DeserializeBusiness(profile.BusinessDocumentJson);
        BrandDocument brand = BusinessProfileDocumentSerializer.DeserializeBrand(profile.BrandDocumentJson);
        IReadOnlyList<BusinessDiscoveryItemDto> items =
            await _discovery.ListItemsAsync(proposalId, cancellationToken).ConfigureAwait(false);

        int applied = 0;
        foreach (BusinessDiscoveryItemDto item in items)
        {
            if (item.ItemState is not (BusinessDiscoveryItemStates.Accepted or BusinessDiscoveryItemStates.Edited))
                continue;

            if (!ValuesMatch(item.CurrentValue, item, business, brand))
                continue;

            string value = item.ProposedValue ?? string.Empty;
            if (!BusinessDiscoveryFieldPathApplier.TryApply(
                    business,
                    brand,
                    item.FieldPath,
                    item.OperationType,
                    value,
                    out string? failure))
            {
                item.ItemState = BusinessDiscoveryItemStates.Failed;
                item.ReviewStatus = BusinessDiscoveryItemStates.Failed;
                continue;
            }

            item.ItemState = BusinessDiscoveryItemStates.Applied;
            item.ReviewStatus = BusinessDiscoveryItemStates.Applied;
            applied++;
        }

        if (applied == 0)
            throw new BusinessDiscoveryValidationException("No accepted suggestions could be applied without conflicts.");

        DateTime now = DateTime.UtcNow;
        int expectedProfileRevision = request.ExpectedProfileRevision;
        profile.BusinessDocumentJson = BusinessProfileDocumentSerializer.SerializeBusiness(business);
        profile.BrandDocumentJson = BusinessProfileDocumentSerializer.SerializeBrand(brand);
        profile.UpdatedUtc = now;
        profile.UpdatedBy = user.Key;
        bool updated = await _profiles.UpdateProfileAsync(
                profile,
                expectedProfileRevision,
                new BusinessAuditDto
                {
                    Id = Guid.NewGuid(),
                    OccurredUtc = now,
                    ActorKey = user.Key,
                    Action = BusinessAuditAction.ProfileUpdate,
                    EntityKind = BusinessAuditEntityKind.Profile,
                    EntityId = profile.Id,
                    ProfileId = profile.Id,
                    SiteRootKey = proposal.SiteRootKey,
                    Detail = $"discovery-apply;proposal={proposalId:N};fields={applied}",
                },
                cancellationToken)
            .ConfigureAwait(false);
        if (!updated)
            throw new BusinessDiscoveryConcurrencyException("The business profile was updated by another editor. Reload and try again.");

        var decisionAudit = new GenerationJobAuditDto
        {
            Id = Guid.NewGuid(),
            OccurredUtc = now,
            ActorKey = user.Key,
            Action = BusinessDiscoveryAuditActions.Applied,
            JobId = proposal.JobId,
            CorrelationId = proposal.CorrelationId,
            Detail = $"applied={applied}",
        };
        await _discovery.TryApplyDecisionsAsync(
                proposalId,
                request.ExpectedRevision,
                BusinessDiscoveryProposalStates.Applied,
                items,
                decisionAudit,
                cancellationToken)
            .ConfigureAwait(false);

        BusinessDiscoveryProposalDto? refreshed = await _discovery.GetAsync(proposalId, cancellationToken).ConfigureAwait(false);
        if (refreshed is null)
            throw new BusinessDiscoveryNotFoundException();
        IReadOnlyList<BusinessDiscoveryItemDto> refreshedItems =
            await _discovery.ListItemsAsync(proposalId, cancellationToken).ConfigureAwait(false);
        return BusinessDiscoveryViewMapper.ToProposalView(refreshed, refreshedItems, canDecide: true);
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

    private async Task<bool> FingerprintsFreshAsync(BusinessDiscoveryJobContext context, CancellationToken cancellationToken)
    {
        IReadOnlyList<KnowledgeSourceDto> sources =
            await _profiles.ListKnowledgeSourcesAsync(context.ProfileId, cancellationToken).ConfigureAwait(false);
        foreach (Guid sourceId in context.SourceIds)
        {
            KnowledgeSourceDto? source = sources.FirstOrDefault(s => s.Id == sourceId);
            if (source is null)
                return false;
            if (context.SourceFingerprints.TryGetValue(sourceId, out string? expected)
                && !string.Equals(source.ContentFingerprint ?? string.Empty, expected, StringComparison.Ordinal))
            {
                return false;
            }
        }

        return true;
    }

    private static BusinessDiscoveryJobContext? ParseContext(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
            return null;
        try
        {
            return JsonSerializer.Deserialize<BusinessDiscoveryJobContext>(json);
        }
        catch (JsonException)
        {
            return null;
        }
    }
}