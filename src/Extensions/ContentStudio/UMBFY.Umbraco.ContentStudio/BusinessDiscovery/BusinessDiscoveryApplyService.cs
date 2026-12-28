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

    Task<BusinessDiscoveryProposalView> ReconcileApplyAsync(
        Guid profileId,
        Guid proposalId,
        int expectedProposalRevision,
        IUser user,
        CancellationToken cancellationToken = default);

    Task<int> RecoverAbandonedAppliesAsync(DateTime nowUtc, CancellationToken cancellationToken = default);
}

public sealed class BusinessDiscoveryApplyService : IBusinessDiscoveryApplyService
{
    private readonly IBusinessProfileStore _profiles;
    private readonly IBusinessDiscoveryProposalStore _discovery;
    private readonly IBusinessDiscoveryApplyStore _applies;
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
        IBusinessDiscoveryApplyStore applies,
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
        _applies = applies ?? throw new ArgumentNullException(nameof(applies));
        _jobs = jobs ?? throw new ArgumentNullException(nameof(jobs));
        _knowledge = knowledge ?? throw new ArgumentNullException(nameof(knowledge));
        _access = access ?? throw new ArgumentNullException(nameof(access));
        _websiteRoots = websiteRoots ?? throw new ArgumentNullException(nameof(websiteRoots));
        _cultures = cultures ?? throw new ArgumentNullException(nameof(cultures));
        _profileService = profileService ?? throw new ArgumentNullException(nameof(profileService));
        _authorization = authorization ?? throw new ArgumentNullException(nameof(authorization));
    }

    public Task<int> RecoverAbandonedAppliesAsync(DateTime nowUtc, CancellationToken cancellationToken = default) =>
        _applies.RecoverAbandonedAppliesAsync(nowUtc, cancellationToken);

    public async Task<BusinessDiscoveryProposalView> ApplyAcceptedAsync(
        Guid profileId,
        Guid proposalId,
        BusinessDiscoveryApplyRequest request,
        IUser user,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(user);

        BusinessDiscoveryApplyDto? openReconcile =
            await _applies.GetOpenNeedsReconciliationForProposalAsync(proposalId, cancellationToken).ConfigureAwait(false);
        if (openReconcile is not null)
            return await ReconcileFromOperationAsync(profileId, proposalId, request.ExpectedRevision, openReconcile, user, cancellationToken)
                .ConfigureAwait(false);

        BusinessDiscoveryProposalDto? proposal = await _discovery.GetAsync(proposalId, cancellationToken).ConfigureAwait(false);
        if (proposal is null || proposal.ProfileId != profileId)
            throw new BusinessDiscoveryNotFoundException();

        if (!string.IsNullOrWhiteSpace(request.IdempotencyKey))
        {
            BusinessDiscoveryApplyDto? keyedApply = await _applies
                .GetByIdempotencyKeyAsync(request.IdempotencyKey.Trim(), cancellationToken)
                .ConfigureAwait(false);
            if (keyedApply is not null)
            {
                EnsureIdempotencyScope(keyedApply, proposalId, profileId, user.Key);
                return await ResolveIdempotentApplyAsync(
                        profileId,
                        proposalId,
                        request.ExpectedRevision,
                        keyedApply,
                        user,
                        cancellationToken)
                    .ConfigureAwait(false);
            }
        }

        if (string.Equals(proposal.State, BusinessDiscoveryProposalStates.Applying, StringComparison.Ordinal))
        {
            await _applies.RecoverAbandonedAppliesAsync(DateTime.UtcNow, cancellationToken).ConfigureAwait(false);
            proposal = await _discovery.GetAsync(proposalId, cancellationToken).ConfigureAwait(false)
                ?? throw new BusinessDiscoveryNotFoundException();
        }

        if (string.Equals(proposal.State, BusinessDiscoveryProposalStates.NeedsReconciliation, StringComparison.Ordinal))
            throw new BusinessDiscoveryValidationException(
                "This proposal requires reconciliation before another apply. Use reconcile.");

        await ValidateApplyPreconditionsAsync(proposal, request, user, cancellationToken).ConfigureAwait(false);

        if (proposal.Revision != request.ExpectedRevision)
            throw new BusinessDiscoveryConcurrencyException("The proposal was updated. Reload and try again.");

        string culture = NormalizeCulture(proposal.Culture);
        bool cultureSpecific = !string.Equals(culture, ContentStudioPersistenceConstants.AllCulturesSentinel, StringComparison.Ordinal);

        IReadOnlyList<BusinessDiscoveryItemDto> items =
            await _discovery.ListItemsAsync(proposalId, cancellationToken).ConfigureAwait(false);

        if (!items.Any(i => i.ItemState is BusinessDiscoveryItemStates.Accepted or BusinessDiscoveryItemStates.Edited))
        {
            if (items.Any(i => i.ItemState is BusinessDiscoveryItemStates.Conflict or BusinessDiscoveryItemStates.Failed))
                throw new BusinessDiscoveryValidationException("Accepted suggestions remain in conflict or failed state.");
            throw new BusinessDiscoveryValidationException("No accepted suggestions are available to apply.");
        }

        DateTime now = DateTime.UtcNow;
        Guid executionOwner = Guid.NewGuid();
        Guid applyId = Guid.NewGuid();
        string idempotencyKey = string.IsNullOrWhiteSpace(request.IdempotencyKey)
            ? $"biz-discovery-apply:{proposalId:N}:{request.ExpectedRevision}:{user.Key:N}"
            : request.IdempotencyKey.Trim();

        BusinessProfileDto profileRow = await _profiles.GetProfileAsync(profileId, cancellationToken).ConfigureAwait(false)
            ?? throw new BusinessDiscoveryNotFoundException();

        BusinessDocument business;
        BrandDocument brand;
        BusinessDocument overlayBusiness = new();
        BrandDocument overlayBrand = new();
        int? cultureOverrideRevision = null;

        if (cultureSpecific)
        {
            business = await _profileService.GetEffectiveBusinessAsync(profileId, culture, user, cancellationToken)
                .ConfigureAwait(false);
            brand = await _profileService.GetEffectiveBrandAsync(profileId, culture, user, cancellationToken)
                .ConfigureAwait(false);
            BusinessCultureOverrideDto? existingOverride =
                await _profiles.GetCultureOverrideAsync(profileId, culture, cancellationToken).ConfigureAwait(false);
            (overlayBusiness, overlayBrand, cultureOverrideRevision) =
                BusinessDiscoveryCultureOverridePatcher.LoadPartialOverlay(existingOverride);

            if (request.ExpectedCultureOverrideRevision.HasValue
                && cultureOverrideRevision.HasValue
                && request.ExpectedCultureOverrideRevision.Value != cultureOverrideRevision.Value)
            {
                throw new BusinessDiscoveryConcurrencyException("The culture override was updated. Reload and try again.");
            }
        }
        else
        {
            business = BusinessProfileDocumentSerializer.DeserializeBusiness(profileRow.BusinessDocumentJson);
            brand = BusinessProfileDocumentSerializer.DeserializeBrand(profileRow.BrandDocumentJson);
        }

        bool businessChanged = false;
        bool brandChanged = false;
        var applyItems = new List<BusinessDiscoveryApplyItemDto>();
        var stagedItems = new List<BusinessDiscoveryItemDto>();
        int conflicts = 0;

        foreach (BusinessDiscoveryItemDto item in items)
        {
            if (item.ItemState is not (BusinessDiscoveryItemStates.Accepted or BusinessDiscoveryItemStates.Edited))
                continue;

            if (!ValuesMatch(item.CurrentValue, item, business, brand))
            {
                item.ItemState = BusinessDiscoveryItemStates.Conflict;
                item.ReviewStatus = BusinessDiscoveryItemStates.Conflict;
                conflicts++;
                applyItems.Add(NewApplyItem(applyId, item, BusinessDiscoveryApplyItemOutcomes.Conflict));
                continue;
            }

            string value = item.ProposedValue ?? string.Empty;
            BusinessDocument targetBusiness = cultureSpecific ? overlayBusiness : business;
            BrandDocument targetBrand = cultureSpecific ? overlayBrand : brand;
            if (!BusinessDiscoveryFieldPathApplier.TryApply(
                    targetBusiness,
                    targetBrand,
                    item.FieldPath,
                    item.OperationType,
                    value,
                    out string? failureDetail))
            {
                item.ItemState = BusinessDiscoveryItemStates.Failed;
                item.ReviewStatus = BusinessDiscoveryItemStates.Failed;
                applyItems.Add(NewApplyItem(applyId, item, BusinessDiscoveryApplyItemOutcomes.Failed, failureDetail));
                continue;
            }

            stagedItems.Add(item);
            applyItems.Add(NewApplyItem(applyId, item, BusinessDiscoveryApplyItemOutcomes.Staged, expectedValue: value));
            if (item.DocumentKind == BusinessDiscoveryDocumentKinds.Business)
                businessChanged = true;
            else if (item.DocumentKind == BusinessDiscoveryDocumentKinds.Brand)
                brandChanged = true;
        }

        if (applyItems.Count == 0 || applyItems.All(i => i.Outcome == BusinessDiscoveryApplyItemOutcomes.Skipped))
            throw new BusinessDiscoveryValidationException("No accepted suggestions could be applied.");

        if (!applyItems.Any(i => i.Outcome == BusinessDiscoveryApplyItemOutcomes.Staged))
        {
            throw new BusinessDiscoveryValidationException(
                "Accepted suggestions could not be applied because the profile changed since review.");
        }

        int fencedRevision = request.ExpectedRevision + 1;
        var applyOperation = new BusinessDiscoveryApplyDto
        {
            Id = applyId,
            ProposalId = proposalId,
            ProposalRevision = fencedRevision,
            ProfileId = profileId,
            SiteRootKey = proposal.SiteRootKey,
            Culture = culture,
            PrincipalKey = user.Key,
            LeaseOwner = executionOwner,
            LeaseExpiresUtc = now.Add(BusinessDiscoveryApplyConstants.DefaultLeaseDuration),
            State = BusinessDiscoveryApplyStates.InProgress,
            ExpectedProfileRevision = request.ExpectedProfileRevision,
            ExpectedOverrideRevision = cultureOverrideRevision ?? request.ExpectedCultureOverrideRevision ?? 0,
            IdempotencyKey = idempotencyKey,
            CreatedUtc = now,
            UpdatedUtc = now,
        };

        bool fenced = await _discovery.TryBeginApplyAsync(
                proposalId,
                request.ExpectedRevision,
                user.Key,
                applyOperation,
                applyItems,
                cancellationToken)
            .ConfigureAwait(false);

        if (!fenced)
        {
            BusinessDiscoveryApplyDto? existing =
                await _applies.GetByIdempotencyKeyAsync(idempotencyKey, cancellationToken).ConfigureAwait(false);
            if (existing is null)
                throw new BusinessDiscoveryConcurrencyException("Another editor is applying this proposal or the revision changed.");

            EnsureIdempotencyScope(existing, proposalId, profileId, user.Key);
            return await ResolveIdempotentApplyAsync(
                    profileId,
                    proposalId,
                    request.ExpectedRevision,
                    existing,
                    user,
                    cancellationToken)
                .ConfigureAwait(false);
        }

        proposal = await _discovery.GetAsync(proposalId, cancellationToken).ConfigureAwait(false)
            ?? throw new BusinessDiscoveryNotFoundException();

        int profileRevision = request.ExpectedProfileRevision;
        int resultOverrideRevision = cultureOverrideRevision ?? 0;
        bool documentMutationAttempted = businessChanged || brandChanged;
        try
        {
            if (cultureSpecific)
            {
                if (businessChanged || brandChanged)
                {
                    await EnsureLeaseAsync(applyOperation.Id, executionOwner, cancellationToken).ConfigureAwait(false);
                    if (businessChanged)
                        applyOperation.BusinessOutcome = BusinessDiscoveryApplyDocumentOutcomes.Succeeded;
                    else
                        applyOperation.BusinessOutcome = BusinessDiscoveryApplyDocumentOutcomes.Skipped;
                    if (brandChanged)
                        applyOperation.BrandOutcome = BusinessDiscoveryApplyDocumentOutcomes.Succeeded;
                    else
                        applyOperation.BrandOutcome = BusinessDiscoveryApplyDocumentOutcomes.Skipped;

                    BusinessCultureOverrideView updated = await _profileService.UpsertCultureOverrideAsync(
                            profileId,
                            new BusinessCultureOverrideWriteRequest
                            {
                                Culture = culture,
                                Business = businessChanged ? overlayBusiness : null,
                                Brand = brandChanged ? overlayBrand : null,
                                ExpectedRevision = cultureOverrideRevision,
                            },
                            user,
                            cancellationToken)
                        .ConfigureAwait(false);
                    resultOverrideRevision = updated.Revision;
                    applyOperation.CultureOverrideOutcome = BusinessDiscoveryApplyDocumentOutcomes.Succeeded;
                    applyOperation.ResultOverrideRevision = resultOverrideRevision;
                    if (businessChanged)
                    {
                        MarkStagedApplied(stagedItems, BusinessDiscoveryDocumentKinds.Business);
                        MarkApplyItemsApplied(applyItems, stagedItems, BusinessDiscoveryDocumentKinds.Business);
                    }

                    if (brandChanged)
                    {
                        MarkStagedApplied(stagedItems, BusinessDiscoveryDocumentKinds.Brand);
                        MarkApplyItemsApplied(applyItems, stagedItems, BusinessDiscoveryDocumentKinds.Brand);
                    }
                }
            }
            else
            {
                if (businessChanged)
                {
                    try
                    {
                        await EnsureLeaseAsync(applyOperation.Id, executionOwner, cancellationToken)
                            .ConfigureAwait(false);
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
                        applyOperation.BusinessOutcome = BusinessDiscoveryApplyDocumentOutcomes.Succeeded;
                        applyOperation.ResultProfileRevision = profileRevision;
                        MarkStagedApplied(stagedItems, BusinessDiscoveryDocumentKinds.Business);
                        MarkApplyItemsApplied(applyItems, stagedItems, BusinessDiscoveryDocumentKinds.Business);
                    }
                    catch
                    {
                        applyOperation.BusinessOutcome = BusinessDiscoveryApplyDocumentOutcomes.Failed;
                        throw;
                    }
                }
                else
                {
                    applyOperation.BusinessOutcome = BusinessDiscoveryApplyDocumentOutcomes.Skipped;
                }

                if (brandChanged)
                {
                    try
                    {
                        await EnsureLeaseAsync(applyOperation.Id, executionOwner, cancellationToken)
                            .ConfigureAwait(false);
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
                        applyOperation.BrandOutcome = BusinessDiscoveryApplyDocumentOutcomes.Succeeded;
                        applyOperation.ResultProfileRevision = profileRevision;
                        MarkStagedApplied(stagedItems, BusinessDiscoveryDocumentKinds.Brand);
                        MarkApplyItemsApplied(applyItems, stagedItems, BusinessDiscoveryDocumentKinds.Brand);
                    }
                    catch
                    {
                        applyOperation.BrandOutcome = BusinessDiscoveryApplyDocumentOutcomes.Failed;
                        foreach (BusinessDiscoveryApplyItemDto applyItem in applyItems.Where(i =>
                                     stagedItems.Any(s => s.Id == i.ProposalItemId
                                         && s.DocumentKind == BusinessDiscoveryDocumentKinds.Brand)))
                            applyItem.Outcome = BusinessDiscoveryApplyItemOutcomes.Failed;
                        if (AnyDocumentSucceeded(applyOperation))
                            applyOperation.State = BusinessDiscoveryApplyStates.NeedsReconciliation;
                        throw;
                    }
                }
                else
                {
                    applyOperation.BrandOutcome = BusinessDiscoveryApplyDocumentOutcomes.Skipped;
                }

                applyOperation.CultureOverrideOutcome = BusinessDiscoveryApplyDocumentOutcomes.Skipped;
            }
        }
        catch (BusinessProfileValidationException)
        {
            applyOperation.State = AnyDocumentSucceeded(applyOperation)
                ? BusinessDiscoveryApplyStates.NeedsReconciliation
                : BusinessDiscoveryApplyStates.Failed;
            await PersistApplyOutcomeAsync(applyOperation, applyItems, executionOwner, cancellationToken)
                .ConfigureAwait(false);
            throw new BusinessDiscoveryValidationException(
                BusinessDiscoveryFailureCodes.UserMessage(BusinessDiscoveryFailureCodes.DocumentValidationFailed));
        }
        catch (BusinessProfileForbiddenException)
        {
            applyOperation.State = AnyDocumentSucceeded(applyOperation)
                ? BusinessDiscoveryApplyStates.NeedsReconciliation
                : BusinessDiscoveryApplyStates.Failed;
            await PersistApplyOutcomeAsync(applyOperation, applyItems, executionOwner, cancellationToken)
                .ConfigureAwait(false);
            throw new BusinessDiscoveryForbiddenException(
                BusinessDiscoveryFailureCodes.UserMessage(BusinessDiscoveryFailureCodes.AuthorizationFailed));
        }
        catch (BusinessProfileConcurrencyException)
        {
            applyOperation.State = AnyDocumentSucceeded(applyOperation)
                ? BusinessDiscoveryApplyStates.NeedsReconciliation
                : BusinessDiscoveryApplyStates.Failed;
            await PersistApplyOutcomeAsync(applyOperation, applyItems, executionOwner, cancellationToken)
                .ConfigureAwait(false);
            throw new BusinessDiscoveryConcurrencyException("The business profile was updated by another editor. Reload and try again.");
        }
        catch (OperationCanceledException)
        {
            applyOperation.State = AnyDocumentSucceeded(applyOperation)
                ? BusinessDiscoveryApplyStates.NeedsReconciliation
                : BusinessDiscoveryApplyStates.Failed;
            applyOperation.Detail = TruncateDetail("cancelled");
            await PersistApplyOutcomeAsync(applyOperation, applyItems, executionOwner, CancellationToken.None)
                .ConfigureAwait(false);
            throw;
        }
        catch (Exception)
        {
            if (AnyDocumentSucceeded(applyOperation))
                applyOperation.State = BusinessDiscoveryApplyStates.NeedsReconciliation;
            else if (documentMutationAttempted)
                applyOperation.State = BusinessDiscoveryApplyStates.NeedsReconciliation;
            else
                applyOperation.State = BusinessDiscoveryApplyStates.Failed;
            applyOperation.Detail = TruncateDetail("document-mutation-failed");
            await PersistApplyOutcomeAsync(applyOperation, applyItems, executionOwner, cancellationToken)
                .ConfigureAwait(false);
            throw new BusinessDiscoveryValidationException(
                BusinessDiscoveryFailureCodes.UserMessage(BusinessDiscoveryFailureCodes.DocumentValidationFailed));
        }

        int appliedCount = applyItems.Count(i => i.Outcome == BusinessDiscoveryApplyItemOutcomes.Applied);
        applyOperation.State = DeriveApplyState(applyOperation, items);
        applyOperation.ResultProfileRevision = profileRevision;
        applyOperation.ResultOverrideRevision = resultOverrideRevision;
        applyOperation.Detail = TruncateDetail($"applied={appliedCount};conflicts={conflicts}");
        await PersistApplyOutcomeAsync(applyOperation, applyItems, executionOwner, cancellationToken)
            .ConfigureAwait(false);

        string proposalState = DeriveFinalProposalState(items);
        bool bookkeepingOk = await TryBookkeepingAsync(
                proposal,
                fencedRevision,
                items,
                user,
                appliedCount,
                proposalState,
                cancellationToken)
            .ConfigureAwait(false);

        if (!bookkeepingOk)
        {
            applyOperation.State = BusinessDiscoveryApplyStates.NeedsReconciliation;
            applyOperation.Detail = TruncateDetail("bookkeeping-incomplete");
            await _applies.UpdateOperationAsync(applyOperation, cancellationToken).ConfigureAwait(false);
            throw new BusinessDiscoveryBookkeepingException(
                "Profile changes were saved but discovery proposal state could not be updated. Reload and reconcile before retrying apply.");
        }

        return await ReloadViewAsync(proposalId, culture, user, cancellationToken).ConfigureAwait(false);
    }

    public async Task<BusinessDiscoveryProposalView> ReconcileApplyAsync(
        Guid profileId,
        Guid proposalId,
        int expectedProposalRevision,
        IUser user,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(user);
        BusinessDiscoveryApplyDto? operation =
            await _applies.GetOpenNeedsReconciliationForProposalAsync(proposalId, cancellationToken).ConfigureAwait(false)
            ?? throw new BusinessDiscoveryValidationException("No reconciliation is required for this proposal.");

        return await ReconcileFromOperationAsync(profileId, proposalId, expectedProposalRevision, operation, user, cancellationToken)
            .ConfigureAwait(false);
    }

    private async Task<BusinessDiscoveryProposalView> ReconcileFromOperationAsync(
        Guid profileId,
        Guid proposalId,
        int expectedProposalRevision,
        BusinessDiscoveryApplyDto operation,
        IUser user,
        CancellationToken cancellationToken)
    {
        BusinessDiscoveryProposalDto? proposal = await _discovery.GetAsync(proposalId, cancellationToken).ConfigureAwait(false);
        if (proposal is null || proposal.ProfileId != profileId)
            throw new BusinessDiscoveryNotFoundException();

        if (operation.State is BusinessDiscoveryApplyStates.Succeeded or BusinessDiscoveryApplyStates.PartiallySucceeded
            && !string.Equals(proposal.State, BusinessDiscoveryProposalStates.NeedsReconciliation, StringComparison.Ordinal)
            && !string.Equals(proposal.State, BusinessDiscoveryProposalStates.Applying, StringComparison.Ordinal))
        {
            return await ReloadViewAsync(proposalId, NormalizeCulture(proposal.Culture), user, cancellationToken)
                .ConfigureAwait(false);
        }

        if (proposal.Revision != expectedProposalRevision)
            throw new BusinessDiscoveryConcurrencyException("The proposal was updated. Reload and try again.");

        GenerationJobDto? job = await _jobs.GetAsync(proposal.JobId, cancellationToken).ConfigureAwait(false);
        BusinessDiscoveryJobContext? context = BusinessDiscoveryJobContextJson.Deserialize(job?.JobContextJson);
        string? accessFailure = await _authorization.ValidateProposalAccessAsync(proposal, context, user, cancellationToken)
            .ConfigureAwait(false);
        if (accessFailure is not null)
            throw new BusinessDiscoveryForbiddenException(BusinessDiscoveryFailureCodes.UserMessage(accessFailure));

        string culture = NormalizeCulture(proposal.Culture);
        bool cultureSpecific = !string.Equals(culture, ContentStudioPersistenceConstants.AllCulturesSentinel, StringComparison.Ordinal);
        BusinessProfileDto profileRow = await _profiles.GetProfileAsync(profileId, cancellationToken).ConfigureAwait(false)
            ?? throw new BusinessDiscoveryNotFoundException();
        BusinessDocument business;
        BrandDocument brand;
        int? persistedOverrideRevision = null;
        if (cultureSpecific)
        {
            // Localized applies mutate override documents only — verify against the override, not the
            // effective (inherited) view, so baseline values cannot falsely satisfy reconciliation.
            BusinessCultureOverrideDto? cultureOverride =
                await _profiles.GetCultureOverrideAsync(profileId, culture, cancellationToken).ConfigureAwait(false);
            (business, brand, persistedOverrideRevision) =
                BusinessDiscoveryCultureOverridePatcher.LoadPartialOverlay(cultureOverride);
        }
        else
        {
            business = BusinessProfileDocumentSerializer.DeserializeBusiness(profileRow.BusinessDocumentJson);
            brand = BusinessProfileDocumentSerializer.DeserializeBrand(profileRow.BrandDocumentJson);
        }

        IReadOnlyList<BusinessDiscoveryItemDto> items =
            await _discovery.ListItemsAsync(proposalId, cancellationToken).ConfigureAwait(false);
        IReadOnlyList<BusinessDiscoveryApplyItemDto> applyItems =
            await _applies.ListItemsAsync(operation.Id, cancellationToken).ConfigureAwait(false);

        VerifyAndAlignReconcileItems(
            operation,
            applyItems,
            items,
            business,
            brand,
            profileRow.Revision,
            persistedOverrideRevision);

        string proposalState = DeriveFinalProposalState(items);
        var audit = new GenerationJobAuditDto
        {
            Id = Guid.NewGuid(),
            OccurredUtc = DateTime.UtcNow,
            ActorKey = user.Key,
            Action = BusinessDiscoveryAuditActions.Applied,
            JobId = proposal.JobId,
            CorrelationId = proposal.CorrelationId,
            Detail = $"reconcile;applyId={operation.Id:N};state={proposalState}",
        };

        operation.State = DeriveApplyState(operation, items);
        operation.UpdatedUtc = DateTime.UtcNow;

        bool ok = await _applies.TryCompleteReconciliationAsync(
                operation,
                proposalId,
                expectedProposalRevision,
                proposalState,
                items,
                audit,
                cancellationToken)
            .ConfigureAwait(false);

        if (!ok)
            throw new BusinessDiscoveryConcurrencyException("Reconciliation could not complete. Reload and try again.");

        await _applies.UpdateItemOutcomesAsync(applyItems, cancellationToken).ConfigureAwait(false);

        return await ReloadViewAsync(proposalId, culture, user, cancellationToken).ConfigureAwait(false);
    }

    internal static void VerifyAndAlignReconcileItems(
        BusinessDiscoveryApplyDto operation,
        IReadOnlyList<BusinessDiscoveryApplyItemDto> applyItems,
        IReadOnlyList<BusinessDiscoveryItemDto> proposalItems,
        BusinessDocument business,
        BrandDocument brand,
        int persistedProfileRevision,
        int? persistedOverrideRevision)
    {
        foreach (BusinessDiscoveryApplyItemDto applyItem in applyItems)
        {
            if (applyItem.Outcome is not (
                BusinessDiscoveryApplyItemOutcomes.Applied or BusinessDiscoveryApplyItemOutcomes.Staged))
                continue;

            BusinessDiscoveryItemDto? proposalItem = proposalItems.FirstOrDefault(i => i.Id == applyItem.ProposalItemId);
            if (proposalItem is null)
                continue;

            string expected = !string.IsNullOrWhiteSpace(applyItem.ExpectedValue)
                ? applyItem.ExpectedValue
                : proposalItem.ProposedValue ?? string.Empty;

            // Revision advancement is supporting concurrency evidence only — never proof of mutation.
            bool revisionAdvanced = RevisionAdvanced(
                operation,
                applyItem.DocumentKind,
                persistedProfileRevision,
                persistedOverrideRevision);

            bool mutationApplied = BusinessDiscoveryFieldPathApplier.TryVerifyMutationApplied(
                business,
                brand,
                applyItem.FieldPath,
                proposalItem.OperationType,
                expected);

            string documentKindOutcome = applyItem.DocumentKind switch
            {
                BusinessDiscoveryDocumentKinds.Business => operation.BusinessOutcome,
                BusinessDiscoveryDocumentKinds.Brand => operation.BrandOutcome,
                _ => operation.CultureOverrideOutcome,
            };

            if (applyItem.Outcome == BusinessDiscoveryApplyItemOutcomes.Applied)
            {
                if (!mutationApplied)
                {
                    applyItem.Outcome = revisionAdvanced
                        ? BusinessDiscoveryApplyItemOutcomes.Conflict
                        : BusinessDiscoveryApplyItemOutcomes.Failed;
                    proposalItem.ItemState = revisionAdvanced
                        ? BusinessDiscoveryItemStates.Conflict
                        : BusinessDiscoveryItemStates.Failed;
                }
                else
                {
                    proposalItem.ItemState = BusinessDiscoveryItemStates.Applied;
                }
            }
            else if (applyItem.Outcome == BusinessDiscoveryApplyItemOutcomes.Staged)
            {
                if (mutationApplied)
                {
                    applyItem.Outcome = BusinessDiscoveryApplyItemOutcomes.Applied;
                    proposalItem.ItemState = BusinessDiscoveryItemStates.Applied;
                }
                else if (string.Equals(documentKindOutcome, BusinessDiscoveryApplyDocumentOutcomes.Failed, StringComparison.Ordinal)
                    && !revisionAdvanced)
                {
                    applyItem.Outcome = BusinessDiscoveryApplyItemOutcomes.Failed;
                    proposalItem.ItemState = BusinessDiscoveryItemStates.Failed;
                }
                else
                {
                    // Mismatch (including unrelated edits that only advanced the revision) stays Conflict/unresolved.
                    applyItem.Outcome = BusinessDiscoveryApplyItemOutcomes.Conflict;
                    proposalItem.ItemState = BusinessDiscoveryItemStates.Conflict;
                    if (revisionAdvanced)
                        applyItem.Detail = TruncateDetail("revision-advanced-without-expected-value");
                }
            }

            proposalItem.ReviewStatus = proposalItem.ItemState;
        }
    }

    /// <summary>
    /// Supporting concurrency signal only. Never use alone to mark an item Applied.
    /// </summary>
    internal static bool RevisionAdvanced(
        BusinessDiscoveryApplyDto operation,
        string documentKind,
        int persistedProfileRevision,
        int? persistedOverrideRevision)
    {
        if (documentKind is BusinessDiscoveryDocumentKinds.Business or BusinessDiscoveryDocumentKinds.Brand)
        {
            return Math.Max(operation.ResultProfileRevision, persistedProfileRevision) > operation.ExpectedProfileRevision;
        }

        return persistedOverrideRevision.HasValue
            && Math.Max(operation.ResultOverrideRevision, persistedOverrideRevision.Value) > operation.ExpectedOverrideRevision;
    }

    private async Task<BusinessDiscoveryProposalView> ResolveIdempotentApplyAsync(
        Guid profileId,
        Guid proposalId,
        int expectedProposalRevision,
        BusinessDiscoveryApplyDto existing,
        IUser user,
        CancellationToken cancellationToken)
    {
        DateTime now = DateTime.UtcNow;
        if (string.Equals(existing.State, BusinessDiscoveryApplyStates.NeedsReconciliation, StringComparison.Ordinal))
        {
            return await ReconcileFromOperationAsync(
                    profileId,
                    proposalId,
                    expectedProposalRevision,
                    existing,
                    user,
                    cancellationToken)
                .ConfigureAwait(false);
        }

        if (existing.State is BusinessDiscoveryApplyStates.Succeeded or BusinessDiscoveryApplyStates.PartiallySucceeded)
        {
            BusinessDiscoveryProposalDto? proposal = await _discovery.GetAsync(proposalId, cancellationToken).ConfigureAwait(false)
                ?? throw new BusinessDiscoveryNotFoundException();
            return await ReloadViewAsync(proposalId, NormalizeCulture(proposal.Culture), user, cancellationToken)
                .ConfigureAwait(false);
        }

        if (string.Equals(existing.State, BusinessDiscoveryApplyStates.InProgress, StringComparison.Ordinal)
            && existing.LeaseExpiresUtc >= now)
        {
            throw new BusinessDiscoveryConcurrencyException(
                "Another apply execution is in progress for this idempotency key.");
        }

        throw new BusinessDiscoveryConcurrencyException(
            "A prior apply attempt must be reconciled or recovered before retrying.");
    }

    private async Task EnsureLeaseAsync(Guid applyId, Guid leaseOwner, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!await _applies.TryRenewLeaseAsync(
                applyId,
                leaseOwner,
                DateTime.UtcNow,
                BusinessDiscoveryApplyConstants.DefaultLeaseDuration,
                cancellationToken)
            .ConfigureAwait(false))
        {
            throw new BusinessDiscoveryConcurrencyException(
                "Apply lease expired or another execution owns this operation.");
        }
    }

    private static void EnsureIdempotencyScope(
        BusinessDiscoveryApplyDto operation,
        Guid proposalId,
        Guid profileId,
        Guid principalKey)
    {
        if (operation.ProposalId != proposalId
            || operation.ProfileId != profileId
            || operation.PrincipalKey != principalKey)
        {
            throw new BusinessDiscoveryConcurrencyException(
                "The idempotency key is already associated with a different apply request.");
        }
    }

    internal static bool AnyDocumentSucceeded(BusinessDiscoveryApplyDto apply) =>
        string.Equals(apply.BusinessOutcome, BusinessDiscoveryApplyDocumentOutcomes.Succeeded, StringComparison.Ordinal)
        || string.Equals(apply.BrandOutcome, BusinessDiscoveryApplyDocumentOutcomes.Succeeded, StringComparison.Ordinal)
        || string.Equals(apply.CultureOverrideOutcome, BusinessDiscoveryApplyDocumentOutcomes.Succeeded, StringComparison.Ordinal);

    private async Task ValidateApplyPreconditionsAsync(
        BusinessDiscoveryProposalDto proposal,
        BusinessDiscoveryApplyRequest request,
        IUser user,
        CancellationToken cancellationToken)
    {
        if (string.Equals(proposal.State, BusinessDiscoveryProposalStates.Applied, StringComparison.Ordinal))
        {
            IReadOnlyList<BusinessDiscoveryItemDto> existingItems =
                await _discovery.ListItemsAsync(proposal.Id, cancellationToken).ConfigureAwait(false);
            bool hasRemaining = existingItems.Any(i =>
                i.ItemState is BusinessDiscoveryItemStates.Accepted or BusinessDiscoveryItemStates.Edited);
            if (!hasRemaining)
                throw new BusinessDiscoveryValidationException("This discovery proposal has already been applied.");
        }

        if (!BusinessDiscoveryProposalStates.CanBeginApply(proposal.State)
            && !string.Equals(proposal.State, BusinessDiscoveryProposalStates.NeedsReconciliation, StringComparison.Ordinal))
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

        BusinessProfileDto profileRow = await _profiles.GetProfileAsync(proposal.ProfileId, cancellationToken).ConfigureAwait(false)
            ?? throw new BusinessDiscoveryNotFoundException();
        if (profileRow.Revision != request.ExpectedProfileRevision)
            throw new BusinessDiscoveryConcurrencyException("The business profile was updated. Reload and try again.");
        if (string.Equals(profileRow.Status, BusinessProfileStatus.Archived, StringComparison.Ordinal))
            throw new BusinessDiscoveryValidationException("Archived profiles cannot be updated.");

        string culture = NormalizeCulture(proposal.Culture);
        await _cultures.EnsureUserMayAccessCultureAsync(user, culture, cancellationToken).ConfigureAwait(false);
    }

    private async Task<bool> TryBookkeepingAsync(
        BusinessDiscoveryProposalDto proposal,
        int expectedRevision,
        IReadOnlyList<BusinessDiscoveryItemDto> items,
        IUser user,
        int appliedCount,
        string? proposalState = null,
        CancellationToken cancellationToken = default)
    {
        proposalState ??= DeriveFinalProposalState(items);
        var audit = new GenerationJobAuditDto
        {
            Id = Guid.NewGuid(),
            OccurredUtc = DateTime.UtcNow,
            ActorKey = user.Key,
            Action = BusinessDiscoveryAuditActions.Applied,
            JobId = proposal.JobId,
            CorrelationId = proposal.CorrelationId,
            Detail = TruncateDetail($"applied={appliedCount};state={proposalState}"),
        };

        return await _discovery.TryCompleteApplyBookkeepingAsync(
                proposal.Id,
                expectedRevision,
                proposalState,
                items,
                audit,
                cancellationToken)
            .ConfigureAwait(false);
    }

    private async Task PersistApplyOutcomeAsync(
        BusinessDiscoveryApplyDto operation,
        IReadOnlyList<BusinessDiscoveryApplyItemDto> items,
        Guid leaseOwner,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        DateTime now = DateTime.UtcNow;
        await EnsureLeaseAsync(operation.Id, leaseOwner, cancellationToken).ConfigureAwait(false);
        operation.UpdatedUtc = now;
        if (!await _applies.TryUpdateOperationWhileOwnedAsync(operation, leaseOwner, now, cancellationToken)
                .ConfigureAwait(false)
            || !await _applies.TryUpdateItemOutcomesWhileOwnedAsync(operation.Id, leaseOwner, now, items, cancellationToken)
                .ConfigureAwait(false))
        {
            throw new BusinessDiscoveryConcurrencyException(
                "Apply lease expired or another execution owns this operation.");
        }
    }

    private async Task<BusinessDiscoveryProposalView> ReloadViewAsync(
        Guid proposalId,
        string culture,
        IUser user,
        CancellationToken cancellationToken)
    {
        BusinessDiscoveryProposalDto? refreshed = await _discovery.GetAsync(proposalId, cancellationToken).ConfigureAwait(false)
            ?? throw new BusinessDiscoveryNotFoundException();
        IReadOnlyList<BusinessDiscoveryItemDto> refreshedItems =
            await _discovery.ListItemsAsync(proposalId, cancellationToken).ConfigureAwait(false);
        bool canDecide = true;
        return BusinessDiscoveryViewMapper.ToProposalView(refreshed, refreshedItems, canDecide, culture);
    }

    private static BusinessDiscoveryApplyItemDto NewApplyItem(
        Guid applyId,
        BusinessDiscoveryItemDto item,
        string outcome,
        string? detail = null,
        string? expectedValue = null) =>
        new()
        {
            Id = Guid.NewGuid(),
            ApplyId = applyId,
            ProposalItemId = item.Id,
            FieldPath = item.FieldPath,
            DocumentKind = item.DocumentKind,
            Outcome = outcome,
            ExpectedValue = expectedValue ?? string.Empty,
            Detail = TruncateDetail(detail ?? string.Empty),
        };

    internal static string DeriveFinalProposalState(IReadOnlyList<BusinessDiscoveryItemDto> items)
    {
        bool blocked = items.Any(i =>
            i.ItemState is BusinessDiscoveryItemStates.Accepted
                or BusinessDiscoveryItemStates.Edited
                or BusinessDiscoveryItemStates.Failed
                or BusinessDiscoveryItemStates.Conflict);
        return blocked
            ? BusinessDiscoveryProposalStates.PartiallyApplied
            : BusinessDiscoveryProposalStates.Applied;
    }

    private static string DeriveApplyState(BusinessDiscoveryApplyDto apply, IReadOnlyList<BusinessDiscoveryItemDto> items)
    {
        bool docFailed = string.Equals(apply.BusinessOutcome, BusinessDiscoveryApplyDocumentOutcomes.Failed, StringComparison.Ordinal)
            || string.Equals(apply.BrandOutcome, BusinessDiscoveryApplyDocumentOutcomes.Failed, StringComparison.Ordinal)
            || string.Equals(apply.CultureOverrideOutcome, BusinessDiscoveryApplyDocumentOutcomes.Failed, StringComparison.Ordinal);
        bool docSucceeded = AnyDocumentSucceeded(apply);
        if (docFailed && docSucceeded)
            return BusinessDiscoveryApplyStates.PartiallySucceeded;
        if (docFailed)
            return BusinessDiscoveryApplyStates.NeedsReconciliation;

        bool blocked = items.Any(i =>
            i.ItemState is BusinessDiscoveryItemStates.Failed
                or BusinessDiscoveryItemStates.Conflict
                or BusinessDiscoveryItemStates.Accepted
                or BusinessDiscoveryItemStates.Edited);
        return blocked
            ? BusinessDiscoveryApplyStates.PartiallySucceeded
            : BusinessDiscoveryApplyStates.Succeeded;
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

    private static string NormalizeCulture(string? culture) =>
        string.IsNullOrWhiteSpace(culture) ? ContentStudioPersistenceConstants.AllCulturesSentinel : culture.Trim();

    private static string TruncateDetail(string value) =>
        value.Length <= ContentStudioPersistenceConstants.MaxFailureMessageLength
            ? value
            : value[..ContentStudioPersistenceConstants.MaxFailureMessageLength];

    private static void MarkStagedApplied(IEnumerable<BusinessDiscoveryItemDto> staged, string documentKind)
    {
        foreach (BusinessDiscoveryItemDto item in staged.Where(i => i.DocumentKind == documentKind))
        {
            item.ItemState = BusinessDiscoveryItemStates.Applied;
            item.ReviewStatus = BusinessDiscoveryItemStates.Applied;
        }
    }

    private static void MarkApplyItemsApplied(
        IList<BusinessDiscoveryApplyItemDto> applyItems,
        IEnumerable<BusinessDiscoveryItemDto> staged,
        string documentKind)
    {
        HashSet<Guid> ids = staged.Where(i => i.DocumentKind == documentKind).Select(i => i.Id).ToHashSet();
        foreach (BusinessDiscoveryApplyItemDto applyItem in applyItems.Where(i => ids.Contains(i.ProposalItemId)))
            applyItem.Outcome = BusinessDiscoveryApplyItemOutcomes.Applied;
    }
}