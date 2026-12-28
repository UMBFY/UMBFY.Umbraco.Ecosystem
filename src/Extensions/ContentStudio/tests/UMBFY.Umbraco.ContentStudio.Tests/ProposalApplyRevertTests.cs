using Microsoft.Extensions.Logging.Abstractions;
using UMBFY.Umbraco.ContentStudio.Apply;
using UMBFY.Umbraco.ContentStudio.Discovery;
using UMBFY.Umbraco.ContentStudio.Discovery.Models;
using UMBFY.Umbraco.ContentStudio.Generation;
using UMBFY.Umbraco.ContentStudio.Health;
using UMBFY.Umbraco.ContentStudio.Health.Models;
using UMBFY.Umbraco.ContentStudio.Jobs;
using UMBFY.Umbraco.ContentStudio.Persistence;
using UMBFY.Umbraco.ContentStudio.Persistence.Dtos;
using UMBFY.Umbraco.ContentStudio.Proposals;
using UMBFY.Umbraco.ContentStudio.Semantics;
using UMBFY.Umbraco.ContentStudio.Tests.Helpers;
using Umbraco.Cms.Core.Models.ContentEditing;
using Umbraco.Cms.Core.Models.Membership;
using Xunit;

namespace UMBFY.Umbraco.ContentStudio.Tests;

public sealed class ProposalApplyRevertTests
{
    private static readonly Guid SiteRoot = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaa0001");
    private static readonly Guid ContentKey = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbb0001");
    private static readonly Guid ContentTypeKey = Guid.Parse("cccccccc-cccc-cccc-cccc-cccccccc0001");
    private static readonly Guid Requester = Guid.Parse("dddddddd-dddd-dddd-dddd-dddddddd0001");
    private static readonly Guid ReviewerKey = Guid.Parse("eeeeeeee-eeee-eeee-eeee-eeeeeeee0001");
    private static readonly Guid OtherSite = Guid.Parse("ffffffff-ffff-ffff-ffff-ffffffffff01");

    [Fact]
    public async Task Apply_AcceptedOnly_WritesDraft_AndMarksApplied()
    {
        Harness harness = await CreateReadyHarnessAsync();
        ApplyOutcomeView outcome = await harness.Apply.ApplyAsync(
            harness.Proposal.Id,
            harness.Proposal.Revision,
            null,
            harness.Reviewer);

        Assert.Equal(ApplyOutcomes.Successful, outcome.Outcome);
        Assert.False(outcome.BookkeepingIncomplete);
        Assert.Equal("v2", outcome.AfterContentVersionId);
        Assert.Single(harness.DraftWriter.Calls);
        Assert.Single(harness.DraftWriter.Calls[0].Properties);
        Assert.Equal("pageTitle", harness.DraftWriter.Calls[0].Properties.First().Alias);
        Assert.Equal("New heading", harness.DraftWriter.Calls[0].Properties.First().Value);

        ProposalDto? stored = await harness.Proposals.GetAsync(harness.Proposal.Id);
        Assert.Equal(ProposalStates.Applied, stored!.State);
        IReadOnlyList<ProposalItemDto> items = await harness.Proposals.ListItemsAsync(harness.Proposal.Id);
        Assert.Contains(items, i => i.ItemState == ProposalItemStates.Applied);
        Assert.Contains(items, i => i.ItemState == ProposalItemStates.Unsupported);
        Assert.DoesNotContain(items, i => i.ItemState == ProposalItemStates.Accepted);
        Assert.Equal(1, harness.Health.AssessCount);
    }

    [Fact]
    public async Task Apply_IgnoresRejectedAndPending_AcceptedOnly()
    {
        Harness harness = await CreateReadyHarnessAsync(acceptPending: false);
        // Accept only first item; leave a second pending.
        await harness.Decisions.AcceptItemAsync(
            harness.Proposal.Id,
            harness.AcceptedItem.Id,
            harness.Proposal.Revision,
            harness.Reviewer);
        ProposalDto? refreshed = await harness.Proposals.GetAsync(harness.Proposal.Id);
        harness.Proposal = refreshed!;

        ApplyOutcomeView outcome = await harness.Apply.ApplyAsync(
            harness.Proposal.Id,
            harness.Proposal.Revision,
            null,
            harness.Reviewer);

        Assert.Equal(ApplyOutcomes.Successful, outcome.Outcome);
        Assert.Single(harness.DraftWriter.Calls[0].Properties);
        Assert.Equal("pageTitle", harness.DraftWriter.Calls[0].Properties.First().Alias);
    }

    [Fact]
    public async Task Apply_PermissionDenial_ThrowsForbidden()
    {
        Harness harness = await CreateReadyHarnessAsync();
        harness.Access.DeniedUpdate.Add(ContentKey);
        await Assert.ThrowsAsync<ApplyForbiddenException>(() =>
            harness.Apply.ApplyAsync(harness.Proposal.Id, harness.Proposal.Revision, null, harness.Reviewer));
        Assert.Empty(harness.DraftWriter.Calls);
    }

    [Fact]
    public async Task Apply_SiteIsolation_HidesForeignContent()
    {
        Harness harness = await CreateReadyHarnessAsync();
        harness.Access.DeniedSites.Add(ContentKey);
        harness.Access.DeniedSites.Add(SiteRoot);
        await Assert.ThrowsAsync<ApplyNotFoundException>(() =>
            harness.Apply.ApplyAsync(harness.Proposal.Id, harness.Proposal.Revision, null, harness.Reviewer));
    }

    [Fact]
    public async Task Apply_FourEyes_BlocksRequester()
    {
        Harness harness = await CreateReadyHarnessAsync(requireFourEyes: true);
        await Assert.ThrowsAsync<ApplyForbiddenException>(() =>
            harness.Apply.ApplyAsync(harness.Proposal.Id, harness.Proposal.Revision, null, harness.RequesterUser));
        ApplyOutcomeView outcome = await harness.Apply.ApplyAsync(
            harness.Proposal.Id,
            harness.Proposal.Revision,
            null,
            harness.Reviewer);
        Assert.Equal(ApplyOutcomes.Successful, outcome.Outcome);
    }

    [Fact]
    public async Task Apply_StaleVersion_RefusesWrite()
    {
        Harness harness = await CreateReadyHarnessAsync();
        harness.ContentReader.ContentVersionId = "changed";
        await Assert.ThrowsAsync<ApplyStaleException>(() =>
            harness.Apply.ApplyAsync(harness.Proposal.Id, harness.Proposal.Revision, null, harness.Reviewer));
        Assert.Empty(harness.DraftWriter.Calls);
    }

    [Fact]
    public async Task Apply_StalePropertyValue_RefusesWrite()
    {
        Harness harness = await CreateReadyHarnessAsync();
        harness.ContentReader.Values["pageTitle"] = "Edited by human";
        await Assert.ThrowsAsync<ApplyStaleException>(() =>
            harness.Apply.ApplyAsync(harness.Proposal.Id, harness.Proposal.Revision, null, harness.Reviewer));
        Assert.Empty(harness.DraftWriter.Calls);
    }

    [Fact]
    public async Task Apply_MappingRevisionMismatch_RefusesWrite()
    {
        Harness harness = await CreateReadyHarnessAsync();
        harness.Mappings.Revision = 99;
        await Assert.ThrowsAsync<ApplyStaleException>(() =>
            harness.Apply.ApplyAsync(harness.Proposal.Id, harness.Proposal.Revision, null, harness.Reviewer));
        Assert.Empty(harness.DraftWriter.Calls);
    }

    [Fact]
    public async Task Apply_InvalidAcceptedValue_RefusesWrite()
    {
        Harness harness = await CreateReadyHarnessAsync();
        // Force an over-long accepted value on the stored item.
        IReadOnlyList<ProposalItemDto> items = await harness.Proposals.ListItemsAsync(harness.Proposal.Id);
        ProposalItemDto accepted = items.Single(i => i.Id == harness.AcceptedItem.Id);
        accepted.ProposedValue = new string('x', ContentStudioPersistenceConstants.MaxProposedValueLength + 1);
        accepted.ConstraintsJson = """{"MaxChars":10,"Mandatory":false}""";
        await harness.Proposals.TryApplyDecisionsAsync(
            harness.Proposal.Id,
            harness.Proposal.Revision,
            ProposalStates.PartiallyAccepted,
            items.Select(i => i.Id == accepted.Id ? accepted : i).ToArray(),
            new GenerationJobAuditDto
            {
                Id = Guid.NewGuid(),
                OccurredUtc = DateTime.UtcNow,
                ActorKey = harness.Reviewer.Key,
                Action = "test.force-invalid",
                JobId = harness.Proposal.JobId,
                CorrelationId = harness.Proposal.CorrelationId,
                Detail = "test",
            });
        ProposalDto? refreshed = await harness.Proposals.GetAsync(harness.Proposal.Id);

        await Assert.ThrowsAsync<ApplyValidationException>(() =>
            harness.Apply.ApplyAsync(refreshed!.Id, refreshed.Revision, null, harness.Reviewer));
        Assert.Empty(harness.DraftWriter.Calls);
    }

    [Fact]
    public async Task Apply_Duplicate_IsIdempotent()
    {
        Harness harness = await CreateReadyHarnessAsync();
        ApplyOutcomeView first = await harness.Apply.ApplyAsync(
            harness.Proposal.Id,
            harness.Proposal.Revision,
            "idem-1",
            harness.Reviewer);
        ApplyOutcomeView second = await harness.Apply.ApplyAsync(
            harness.Proposal.Id,
            harness.Proposal.Revision,
            "idem-1",
            harness.Reviewer);

        Assert.Equal(first.ApplyId, second.ApplyId);
        Assert.True(second.IdempotentReplay);
        Assert.Single(harness.DraftWriter.Calls);
    }

    [Fact]
    public async Task Apply_IdempotentReplay_DifferentPrincipal_DoesNotDiscloseOutcome()
    {
        Harness harness = await CreateReadyHarnessAsync();
        ApplyOutcomeView first = await harness.Apply.ApplyAsync(
            harness.Proposal.Id,
            harness.Proposal.Revision,
            "foreign-key",
            harness.Reviewer);

        var other = new FakeUser { Key = Guid.Parse("11111111-1111-1111-1111-111111110002") };
        ApplyNotFoundException ex = await Assert.ThrowsAsync<ApplyNotFoundException>(() =>
            harness.Apply.ApplyAsync(
                harness.Proposal.Id,
                harness.Proposal.Revision,
                "foreign-key",
                other));

        Assert.DoesNotContain(first.ApplyId.ToString("N"), ex.Message, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(first.ApplyId.ToString(), ex.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Single(harness.DraftWriter.Calls);
    }

    [Fact]
    public async Task Apply_IdempotentReplay_PermissionRevoked_ThrowsForbidden()
    {
        Harness harness = await CreateReadyHarnessAsync();
        ApplyOutcomeView first = await harness.Apply.ApplyAsync(
            harness.Proposal.Id,
            harness.Proposal.Revision,
            "revoke-key",
            harness.Reviewer);

        harness.Access.DeniedUpdate.Add(ContentKey);
        await Assert.ThrowsAsync<ApplyForbiddenException>(() =>
            harness.Apply.ApplyAsync(
                harness.Proposal.Id,
                harness.Proposal.Revision,
                "revoke-key",
                harness.Reviewer));

        Assert.Equal(first.ApplyId, first.ApplyId);
        Assert.Single(harness.DraftWriter.Calls);
    }

    [Fact]
    public async Task Apply_LanguageRevoked_ReturnsNotFound_WithoutDraftWrite()
    {
        Harness harness = await CreateReadyHarnessAsync();
        harness.Cultures.UserDeniedCultures[harness.Reviewer.Key] =
            new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "en" };

        await Assert.ThrowsAsync<ApplyNotFoundException>(() =>
            harness.Apply.ApplyAsync(
                harness.Proposal.Id,
                harness.Proposal.Revision,
                "lang-denied",
                harness.Reviewer));

        Assert.Empty(harness.DraftWriter.Calls);
    }

    [Fact]
    public async Task Apply_IdempotentReplay_LanguageRevoked_ReturnsNotFound()
    {
        Harness harness = await CreateReadyHarnessAsync();
        ApplyOutcomeView first = await harness.Apply.ApplyAsync(
            harness.Proposal.Id,
            harness.Proposal.Revision,
            "lang-replay",
            harness.Reviewer);

        harness.Cultures.UserDeniedCultures[harness.Reviewer.Key] =
            new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "en" };

        await Assert.ThrowsAsync<ApplyNotFoundException>(() =>
            harness.Apply.ApplyAsync(
                harness.Proposal.Id,
                harness.Proposal.Revision,
                "lang-replay",
                harness.Reviewer));

        Assert.Single(harness.DraftWriter.Calls);
        Assert.NotEqual(Guid.Empty, first.ApplyId);
    }

    [Fact]
    public async Task Proposal_GetAuthorized_LanguageRevoked_ReturnsNull()
    {
        Harness harness = await CreateReadyHarnessAsync();
        harness.Cultures.UserDeniedCultures[harness.Reviewer.Key] =
            new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "en" };

        ProposalView? viewed = await harness.Decisions.GetAuthorizedAsync(harness.Proposal.Id, harness.Reviewer);
        Assert.Null(viewed);
    }

    [Fact]
    public async Task Apply_ScopeReplay_AuthorizedForeignPrincipal_ConflictsWithoutOutcome()
    {
        Harness harness = await CreateReadyHarnessAsync();
        ApplyOutcomeView first = await harness.Apply.ApplyAsync(
            harness.Proposal.Id,
            harness.Proposal.Revision,
            null,
            harness.Reviewer);

        // Same Browse scope as reviewer — authorized to learn a foreign apply claimed the revision.
        var other = new FakeUser { Key = Guid.Parse("11111111-1111-1111-1111-111111110003") };
        ApplyConflictException ex = await Assert.ThrowsAsync<ApplyConflictException>(() =>
            harness.Apply.ApplyAsync(
                harness.Proposal.Id,
                harness.Proposal.Revision,
                null,
                other));

        Assert.Contains("another principal", ex.Message, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(first.ApplyId.ToString("N"), ex.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Single(harness.DraftWriter.Calls);
    }

    [Fact]
    public async Task Apply_ScopeReplay_UnauthorizedForeignPrincipal_ReturnsNotFound()
    {
        Harness harness = await CreateReadyHarnessAsync();
        ApplyOutcomeView first = await harness.Apply.ApplyAsync(
            harness.Proposal.Id,
            harness.Proposal.Revision,
            null,
            harness.Reviewer);

        var other = new FakeUser { Key = Guid.Parse("11111111-1111-1111-1111-111111110005") };
        harness.Access.UserDeniedSites[other.Key] = [ContentKey, SiteRoot];

        ApplyNotFoundException ex = await Assert.ThrowsAsync<ApplyNotFoundException>(() =>
            harness.Apply.ApplyAsync(
                harness.Proposal.Id,
                harness.Proposal.Revision,
                null,
                other));

        Assert.DoesNotContain(first.ApplyId.ToString("N"), ex.Message, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("another principal", ex.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Single(harness.DraftWriter.Calls);
    }

    [Fact]
    public async Task Apply_SameKeyDifferentRequestIdentity_RejectsConflict()
    {
        Harness harness = await CreateReadyHarnessAsync();
        ApplyOutcomeView first = await harness.Apply.ApplyAsync(
            harness.Proposal.Id,
            harness.Proposal.Revision,
            "shared-apply-key",
            harness.Reviewer);

        // Same key, different expected revision → conflicting request identity.
        ApplyConflictException ex = await Assert.ThrowsAsync<ApplyConflictException>(() =>
            harness.Apply.ApplyAsync(
                harness.Proposal.Id,
                harness.Proposal.Revision + 1,
                "shared-apply-key",
                harness.Reviewer));

        Assert.Contains("idempotency key", ex.Message, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(first.ApplyId.ToString("N"), ex.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Single(harness.DraftWriter.Calls);
    }

    [Fact]
    public async Task Revert_IdempotentReplay_DifferentPrincipal_DoesNotDiscloseOutcome()
    {
        Harness harness = await CreateReadyHarnessAsync();
        ApplyOutcomeView applied = await harness.Apply.ApplyAsync(
            harness.Proposal.Id,
            harness.Proposal.Revision,
            null,
            harness.Reviewer);
        harness.ContentReader.Values["pageTitle"] = "New heading";
        harness.ContentReader.ContentVersionId = "v2";
        harness.DraftWriter.NextVersionId = "v3";

        ApplyOutcomeView reverted = await harness.Revert.RevertAsync(applied.ApplyId, "revert-key", harness.Reviewer);
        var other = new FakeUser { Key = Guid.Parse("11111111-1111-1111-1111-111111110004") };

        ApplyNotFoundException ex = await Assert.ThrowsAsync<ApplyNotFoundException>(() =>
            harness.Revert.RevertAsync(applied.ApplyId, "revert-key", other));

        Assert.DoesNotContain(reverted.ApplyId.ToString("N"), ex.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(2, harness.DraftWriter.Calls.Count);
    }

    [Fact]
    public async Task Revert_ScopeReplay_UnauthorizedForeignPrincipal_ReturnsNotFound()
    {
        Harness harness = await CreateReadyHarnessAsync();
        ApplyOutcomeView applied = await harness.Apply.ApplyAsync(
            harness.Proposal.Id,
            harness.Proposal.Revision,
            null,
            harness.Reviewer);
        harness.ContentReader.Values["pageTitle"] = "New heading";
        harness.ContentReader.ContentVersionId = "v2";
        harness.DraftWriter.NextVersionId = "v3";

        ApplyOutcomeView reverted = await harness.Revert.RevertAsync(applied.ApplyId, null, harness.Reviewer);
        var other = new FakeUser { Key = Guid.Parse("11111111-1111-1111-1111-111111110006") };
        harness.Access.UserDeniedSites[other.Key] = [ContentKey, SiteRoot];

        ApplyNotFoundException ex = await Assert.ThrowsAsync<ApplyNotFoundException>(() =>
            harness.Revert.RevertAsync(applied.ApplyId, null, other));

        Assert.DoesNotContain(reverted.ApplyId.ToString("N"), ex.Message, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("another principal", ex.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(2, harness.DraftWriter.Calls.Count);
    }

    [Fact]
    public async Task Revert_PermissionRevoked_BlocksReplay()
    {
        Harness harness = await CreateReadyHarnessAsync();
        ApplyOutcomeView applied = await harness.Apply.ApplyAsync(
            harness.Proposal.Id,
            harness.Proposal.Revision,
            null,
            harness.Reviewer);
        harness.ContentReader.Values["pageTitle"] = "New heading";
        harness.ContentReader.ContentVersionId = "v2";
        harness.DraftWriter.NextVersionId = "v3";

        ApplyOutcomeView reverted = await harness.Revert.RevertAsync(applied.ApplyId, "revert-revoke", harness.Reviewer);
        harness.Access.DeniedUpdate.Add(ContentKey);

        await Assert.ThrowsAsync<ApplyForbiddenException>(() =>
            harness.Revert.RevertAsync(applied.ApplyId, "revert-revoke", harness.Reviewer));

        Assert.False(reverted.IdempotentReplay);
        Assert.Equal(2, harness.DraftWriter.Calls.Count);
    }

    [Fact]
    public async Task Revert_LanguageRevoked_ReturnsNotFound_WithoutDraftWrite()
    {
        Harness harness = await CreateReadyHarnessAsync();
        ApplyOutcomeView applied = await harness.Apply.ApplyAsync(
            harness.Proposal.Id,
            harness.Proposal.Revision,
            null,
            harness.Reviewer);
        harness.ContentReader.Values["pageTitle"] = "New heading";
        harness.ContentReader.ContentVersionId = "v2";
        harness.DraftWriter.NextVersionId = "v3";

        int writesBefore = harness.DraftWriter.Calls.Count;
        harness.Cultures.UserDeniedCultures[harness.Reviewer.Key] =
            new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "en" };

        await Assert.ThrowsAsync<ApplyNotFoundException>(() =>
            harness.Revert.RevertAsync(applied.ApplyId, "lang-revert", harness.Reviewer));

        Assert.Equal(writesBefore, harness.DraftWriter.Calls.Count);
    }

    [Fact]
    public async Task Reconcile_LanguageRevoked_ReturnsNotFound()
    {
        Harness harness = await CreateReadyHarnessAsync();
        ApplyOutcomeView applied = await harness.Apply.ApplyAsync(
            harness.Proposal.Id,
            harness.Proposal.Revision,
            null,
            harness.Reviewer);

        harness.Cultures.UserDeniedCultures[harness.Reviewer.Key] =
            new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "en" };

        await Assert.ThrowsAsync<ApplyNotFoundException>(() =>
            harness.Apply.ReconcileApplyBookkeepingAsync(applied.ApplyId, harness.Reviewer));
    }

    [Fact]
    public async Task Apply_ConcurrentSecondClaim_ReturnsExistingOrConflictsWithoutSecondSave()
    {
        Harness harness = await CreateReadyHarnessAsync();
        ApplyOutcomeView first = await harness.Apply.ApplyAsync(
            harness.Proposal.Id,
            harness.Proposal.Revision,
            null,
            harness.Reviewer);

        // Simulate a second node racing with the same scope after success.
        ApplyOutcomeView second = await harness.Apply.ApplyAsync(
            harness.Proposal.Id,
            first.ProposalRevision,
            null,
            harness.Reviewer);

        Assert.Equal(first.ApplyId, second.ApplyId);
        Assert.True(second.IdempotentReplay);
        Assert.Single(harness.DraftWriter.Calls);
    }

    [Fact]
    public async Task Apply_DraftSaveFailure_LeavesProposalUnapplied()
    {
        Harness harness = await CreateReadyHarnessAsync();
        harness.DraftWriter.FailNext = true;
        await Assert.ThrowsAsync<ApplyValidationException>(() =>
            harness.Apply.ApplyAsync(harness.Proposal.Id, harness.Proposal.Revision, null, harness.Reviewer));

        ProposalDto? stored = await harness.Proposals.GetAsync(harness.Proposal.Id);
        Assert.NotEqual(ProposalStates.Applied, stored!.State);
    }

    [Fact]
    public async Task Apply_BookkeepingFailure_SurfacesBookkeepingIncomplete()
    {
        Harness harness = await CreateReadyHarnessAsync();
        harness.Applies.FailNextBookkeeping = true;
        ApplyOutcomeView outcome = await harness.Apply.ApplyAsync(
            harness.Proposal.Id,
            harness.Proposal.Revision,
            null,
            harness.Reviewer);

        Assert.Equal(ApplyOutcomes.BookkeepingIncomplete, outcome.Outcome);
        Assert.True(outcome.BookkeepingIncomplete);
        Assert.True(outcome.RevertAvailable);
        Assert.Single(harness.DraftWriter.Calls);

        // Package proposal bookkeeping did not complete — draft is authoritative; do not claim Applied.
        ProposalDto? stored = await harness.Proposals.GetAsync(harness.Proposal.Id);
        Assert.NotEqual(ProposalStates.Applied, stored!.State);

        // Same-scope retry is idempotent (no second draft write).
        ApplyOutcomeView replay = await harness.Apply.ApplyAsync(
            harness.Proposal.Id,
            harness.Proposal.Revision,
            null,
            harness.Reviewer);
        Assert.Equal(outcome.ApplyId, replay.ApplyId);
        Assert.True(replay.IdempotentReplay);
        Assert.Single(harness.DraftWriter.Calls);
    }

    [Fact]
    public async Task Apply_BookkeepingIncomplete_CanBeReverted()
    {
        Harness harness = await CreateReadyHarnessAsync();
        harness.Applies.FailNextBookkeeping = true;
        ApplyOutcomeView applied = await harness.Apply.ApplyAsync(
            harness.Proposal.Id,
            harness.Proposal.Revision,
            null,
            harness.Reviewer);
        Assert.Equal(ApplyOutcomes.BookkeepingIncomplete, applied.Outcome);

        harness.ContentReader.Values["pageTitle"] = "New heading";
        harness.ContentReader.ContentVersionId = "v2";
        harness.DraftWriter.NextVersionId = "v3";

        ApplyOutcomeView reverted = await harness.Revert.RevertAsync(applied.ApplyId, null, harness.Reviewer);
        Assert.Equal(ApplyOutcomes.Successful, reverted.Outcome);
        Assert.Equal(2, harness.DraftWriter.Calls.Count);
        Assert.Equal("Old", harness.DraftWriter.Calls[1].Properties.First().Value);

        RevertAvailabilityView availability = await harness.Revert.GetAvailabilityAsync(applied.ApplyId, harness.Reviewer);
        Assert.False(availability.Available);
        Assert.Equal("already-reverted", availability.UnavailableReason);
    }

    [Fact]
    public async Task Reconcile_BookkeepingIncomplete_WhenDraftMatches_CompletesProposal_WithoutSecondDraftWrite()
    {
        Harness harness = await CreateReadyHarnessAsync();
        harness.Applies.FailNextBookkeeping = true;
        ApplyOutcomeView applied = await harness.Apply.ApplyAsync(
            harness.Proposal.Id,
            harness.Proposal.Revision,
            null,
            harness.Reviewer);
        Assert.Equal(ApplyOutcomes.BookkeepingIncomplete, applied.Outcome);
        Assert.Single(harness.DraftWriter.Calls);

        // Draft already holds applied values (writer succeeded before bookkeeping failed).
        harness.ContentReader.Values["pageTitle"] = "New heading";
        harness.ContentReader.ContentVersionId = "v2";

        ApplyOutcomeView reconciled = await harness.Apply.ReconcileApplyBookkeepingAsync(
            applied.ApplyId,
            harness.Reviewer);

        Assert.Equal(ApplyOutcomes.Successful, reconciled.Outcome);
        Assert.False(reconciled.BookkeepingIncomplete);
        Assert.Single(harness.DraftWriter.Calls);

        ProposalDto? stored = await harness.Proposals.GetAsync(harness.Proposal.Id);
        Assert.Equal(ProposalStates.Applied, stored!.State);
        Assert.Contains(
            harness.Jobs.AuditTrail,
            a => a.Action == ProposalAuditActions.ApplyBookkeepingReconciled);

        // Idempotent second reconcile.
        ApplyOutcomeView replay = await harness.Apply.ReconcileApplyBookkeepingAsync(
            applied.ApplyId,
            harness.Reviewer);
        Assert.Equal(reconciled.ApplyId, replay.ApplyId);
        Assert.True(replay.IdempotentReplay);
        Assert.Single(harness.DraftWriter.Calls);
    }

    [Fact]
    public async Task Reconcile_BookkeepingIncomplete_WhenDraftMismatches_Conflicts_WithoutOverwrite()
    {
        Harness harness = await CreateReadyHarnessAsync();
        harness.Applies.FailNextBookkeeping = true;
        ApplyOutcomeView applied = await harness.Apply.ApplyAsync(
            harness.Proposal.Id,
            harness.Proposal.Revision,
            null,
            harness.Reviewer);

        // Human edited the draft after the incomplete apply — do not overwrite.
        harness.ContentReader.Values["pageTitle"] = "Human edit after incomplete apply";
        harness.ContentReader.ContentVersionId = "v2";

        await Assert.ThrowsAsync<ApplyConflictException>(() =>
            harness.Apply.ReconcileApplyBookkeepingAsync(applied.ApplyId, harness.Reviewer));

        ProposalDto? stored = await harness.Proposals.GetAsync(harness.Proposal.Id);
        Assert.NotEqual(ProposalStates.Applied, stored!.State);
        Assert.Single(harness.DraftWriter.Calls);
    }

    [Fact]
    public async Task Revert_BookkeepingFailure_SurfacesBookkeepingIncomplete_AndBlocksSecondRevert()
    {
        Harness harness = await CreateReadyHarnessAsync();
        ApplyOutcomeView applied = await harness.Apply.ApplyAsync(
            harness.Proposal.Id,
            harness.Proposal.Revision,
            null,
            harness.Reviewer);
        harness.ContentReader.Values["pageTitle"] = "New heading";
        harness.ContentReader.ContentVersionId = "v2";
        harness.DraftWriter.NextVersionId = "v3";

        harness.Applies.FailNextBookkeeping = true;
        ApplyOutcomeView reverted = await harness.Revert.RevertAsync(applied.ApplyId, null, harness.Reviewer);
        Assert.Equal(ApplyOutcomes.BookkeepingIncomplete, reverted.Outcome);
        Assert.True(reverted.BookkeepingIncomplete);
        Assert.Equal(2, harness.DraftWriter.Calls.Count);

        ApplyOperationDto? source = await harness.Applies.GetAsync(applied.ApplyId);
        Assert.Equal(reverted.ApplyId, source!.LinkedOperationId);

        RevertAvailabilityView availability = await harness.Revert.GetAvailabilityAsync(applied.ApplyId, harness.Reviewer);
        Assert.False(availability.Available);
        Assert.Equal("already-reverted", availability.UnavailableReason);

        ApplyOutcomeView replay = await harness.Revert.RevertAsync(applied.ApplyId, null, harness.Reviewer);
        Assert.Equal(reverted.ApplyId, replay.ApplyId);
        Assert.True(replay.IdempotentReplay);
        Assert.Equal(2, harness.DraftWriter.Calls.Count);
    }

    [Fact]
    public async Task Revert_RestoresEligibleFields_ReportsConflicts()
    {
        Harness harness = await CreateReadyHarnessAsync(withSecondAccepted: true);
        ApplyOutcomeView applied = await harness.Apply.ApplyAsync(
            harness.Proposal.Id,
            harness.Proposal.Revision,
            null,
            harness.Reviewer);

        // Simulate draft writer effects: applied values now live on the document.
        harness.ContentReader.Values["pageTitle"] = "New heading";
        harness.ContentReader.Values["seoTitle"] = "New seo";
        harness.ContentReader.ContentVersionId = "v2";

        // Human edits seoTitle after apply → conflict; pageTitle still holds applied value.
        harness.ContentReader.Values["seoTitle"] = "Human edit";
        harness.ContentReader.ContentVersionId = "v3";
        harness.DraftWriter.NextVersionId = "v4";

        ApplyOutcomeView reverted = await harness.Revert.RevertAsync(applied.ApplyId, null, harness.Reviewer);
        Assert.Equal(ApplyOutcomes.PartialSuccess, reverted.Outcome);
        Assert.Contains(reverted.Items, i => i.ItemOutcome == ApplyItemOutcomes.Reverted && i.PropertyAlias == "pageTitle");
        Assert.Contains(reverted.Items, i => i.ItemOutcome == ApplyItemOutcomes.RevertConflict && i.PropertyAlias == "seoTitle");
        Assert.Equal(2, harness.DraftWriter.Calls.Count);
        // Eligible field restored; conflicted live value re-asserted so partial updates do not wipe human edits.
        Assert.Equal(2, harness.DraftWriter.Calls[1].Properties.Count());
        Assert.Contains(harness.DraftWriter.Calls[1].Properties, p => p.Alias == "pageTitle" && Equals(p.Value, "Old"));
        Assert.Contains(harness.DraftWriter.Calls[1].Properties, p => p.Alias == "seoTitle" && Equals(p.Value, "Human edit"));
    }

    [Fact]
    public async Task Revert_ExpiredRetention_ReturnsGonePath()
    {
        Harness harness = await CreateReadyHarnessAsync();
        ApplyOutcomeView applied = await harness.Apply.ApplyAsync(
            harness.Proposal.Id,
            harness.Proposal.Revision,
            null,
            harness.Reviewer);

        ApplyOperationDto? op = await harness.Applies.GetAsync(applied.ApplyId);
        op!.RevertAvailableUntilUtc = DateTime.UtcNow.AddDays(-1);
        op.ValuesRetained = false;
        await harness.Applies.UpdateOutcomeAsync(op);

        await Assert.ThrowsAsync<ApplyRetentionExpiredException>(() =>
            harness.Revert.RevertAsync(applied.ApplyId, null, harness.Reviewer));
    }

    [Fact]
    public async Task Revert_Duplicate_IsIdempotent()
    {
        Harness harness = await CreateReadyHarnessAsync();
        ApplyOutcomeView applied = await harness.Apply.ApplyAsync(
            harness.Proposal.Id,
            harness.Proposal.Revision,
            null,
            harness.Reviewer);
        harness.ContentReader.Values["pageTitle"] = "New heading";
        harness.ContentReader.ContentVersionId = "v2";
        harness.DraftWriter.NextVersionId = "v3";

        ApplyOutcomeView first = await harness.Revert.RevertAsync(applied.ApplyId, "rev-1", harness.Reviewer);
        ApplyOutcomeView second = await harness.Revert.RevertAsync(applied.ApplyId, "rev-1", harness.Reviewer);
        Assert.Equal(first.ApplyId, second.ApplyId);
        Assert.True(second.IdempotentReplay);
        Assert.Equal(2, harness.DraftWriter.Calls.Count);
    }

    [Fact]
    public async Task Apply_UnrelatedProperties_NotIncludedInUpdateModel()
    {
        Harness harness = await CreateReadyHarnessAsync();
            harness.ContentReader.Values["otherField"] = "keep-me";
            ApplyOutcomeView outcome = await harness.Apply.ApplyAsync(
            harness.Proposal.Id,
            harness.Proposal.Revision,
            null,
            harness.Reviewer);
        Assert.Equal(ApplyOutcomes.Successful, outcome.Outcome);
        Assert.DoesNotContain(harness.DraftWriter.Calls[0].Properties, p => p.Alias == "otherField");
        Assert.Equal("keep-me", harness.ContentReader.Values["otherField"]);
    }

    private static Task<Harness> CreateReadyHarnessAsync(
        string liveVersion = "v1",
        string liveTitle = "Old",
        int mappingRevision = 1,
        bool requireFourEyes = false,
        bool acceptPending = true,
        bool withSecondAccepted = false) =>
        Harness.CreateAsync(liveVersion, liveTitle, mappingRevision, requireFourEyes, acceptPending, withSecondAccepted);

    private sealed class Harness
    {
        public static async Task<Harness> CreateAsync(
            string liveVersion,
            string liveTitle,
            int mappingRevision,
            bool requireFourEyes,
            bool acceptPending,
            bool withSecondAccepted)
        {
            var harness = new Harness(liveVersion, liveTitle, mappingRevision, requireFourEyes, withSecondAccepted);
            if (acceptPending)
            {
                ProposalView view = await harness.Decisions.AcceptItemAsync(
                    harness.Proposal.Id,
                    harness.AcceptedItem.Id,
                    harness.Proposal.Revision,
                    harness.Reviewer);
                if (withSecondAccepted)
                {
                    view = await harness.Decisions.AcceptItemAsync(
                        harness.Proposal.Id,
                        harness.SecondItem!.Id,
                        view.Revision,
                        harness.Reviewer);
                }

                harness.Proposal = (await harness.Proposals.GetAsync(harness.Proposal.Id))!;
                // After accept, live values still match before hashes.
                harness.ContentReader.Values["pageTitle"] = liveTitle;
                if (withSecondAccepted)
                    harness.ContentReader.Values["seoTitle"] = "Old seo";
                _ = view;
            }

            return harness;
        }

        private Harness(
            string liveVersion,
            string liveTitle,
            int mappingRevision,
            bool requireFourEyes,
            bool withSecondAccepted)
        {
            Jobs = new InMemoryGenerationJobStore();
            Proposals = new InMemoryProposalStore(Jobs);
            Applies = new InMemoryApplyStore(Proposals, Jobs);
            Access = new FakeAccessService();
            Reviewer = new FakeUser { Key = ReviewerKey };
            RequesterUser = new FakeUser { Key = Requester };
            DraftWriter = new FakeDraftWriter();
            Health = new FakeHealth();
            ContentReader = new MutableContentReader(
                ContentKey,
                ContentTypeKey,
                liveVersion,
                new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase)
                {
                    ["pageTitle"] = liveTitle,
                    ["seoTitle"] = "Old seo",
                    ["otherField"] = "keep-me",
                });

            Guid proposalId = Guid.NewGuid();
            var job = new GenerationJobDto
            {
                Id = Guid.NewGuid(),
                State = GenerationJobStates.Completed,
                Revision = 3,
                SiteRootKey = SiteRoot,
                ContentKey = ContentKey,
                Culture = "en",
                ScopeKind = "Improve",
                JobType = "generate-fields",
                RequestedRolesJson = "[]",
                RequestedByPrincipalKey = Requester,
                ProviderConnectionId = Guid.NewGuid(),
                ProviderId = "fake",
                ModelId = "fake-model",
                PromptTemplateVersion = GenerationPromptTemplates.Version,
                ContentVersionId = "v1",
                SchemaFingerprint = "fp-1",
                MappingRevision = 0, // replaced with effective fingerprint below
                IdempotencyKey = Guid.NewGuid().ToString("N"),
                CorrelationId = Guid.NewGuid(),
                CreatedUtc = DateTime.UtcNow,
                UpdatedUtc = DateTime.UtcNow,
                ExpiresUtc = DateTime.UtcNow.AddDays(30),
                ProposalId = proposalId,
                LeaseOwner = string.Empty,
            };
            Mappings = new StubMappings(mappingRevision);
            int effectiveMappingRevision = Mappings.EffectiveRevision(ContentTypeKey, SiteRoot, "en");
            job.MappingRevision = effectiveMappingRevision;
            Jobs.SeedRunning(job);

            AcceptedItem = new ProposalItemDto
            {
                Id = Guid.NewGuid(),
                ProposalId = proposalId,
                Role = SemanticRole.PageHeading,
                PropertyTypeKey = Guid.NewGuid(),
                PropertyAlias = "pageTitle",
                Culture = "en",
                EditorKind = PropertyEditorKind.ShortText,
                BindingFingerprint = "bind-1",
                BeforeValueHash = GenerationOutputValidator.HashValue(liveTitle),
                BeforeValue = liveTitle,
                ProposedValue = "New heading",
                ConstraintsJson = """{"MaxChars":200,"Mandatory":false}""",
                ItemState = ProposalItemStates.Pending,
                SortOrder = 0,
            };

            var unsupported = new ProposalItemDto
            {
                Id = Guid.NewGuid(),
                ProposalId = proposalId,
                Role = SemanticRole.Robots,
                PropertyTypeKey = Guid.NewGuid(),
                PropertyAlias = "robots",
                Culture = "en",
                EditorKind = PropertyEditorKind.ShortText,
                BindingFingerprint = "bind-2",
                BeforeValueHash = GenerationOutputValidator.HashValue(null),
                ItemState = ProposalItemStates.Unsupported,
                UnsupportedReason = "unsupported",
                SortOrder = 2,
            };

            List<ProposalItemDto> seedItems = [AcceptedItem, unsupported];
            if (withSecondAccepted)
            {
                SecondItem = new ProposalItemDto
                {
                    Id = Guid.NewGuid(),
                    ProposalId = proposalId,
                    Role = SemanticRole.SeoTitle,
                    PropertyTypeKey = Guid.NewGuid(),
                    PropertyAlias = "seoTitle",
                    Culture = "en",
                    EditorKind = PropertyEditorKind.ShortText,
                    BindingFingerprint = "bind-3",
                    BeforeValueHash = GenerationOutputValidator.HashValue("Old seo"),
                    BeforeValue = "Old seo",
                    ProposedValue = "New seo",
                    ConstraintsJson = """{"MaxChars":200,"Mandatory":false}""",
                    ItemState = ProposalItemStates.Pending,
                    SortOrder = 1,
                };
                seedItems.Insert(1, SecondItem);
            }

            Proposal = new ProposalDto
            {
                Id = proposalId,
                JobId = job.Id,
                State = ProposalStates.ReadyForReview,
                Revision = 1,
                SiteRootKey = SiteRoot,
                ContentKey = ContentKey,
                Culture = "en",
                ContentVersionId = "v1",
                SchemaFingerprint = "fp-1",
                MappingRevision = effectiveMappingRevision,
                PromptTemplateVersion = GenerationPromptTemplates.Version,
                ProviderId = "fake",
                ModelId = "fake-model",
                CorrelationId = job.CorrelationId,
                CreatedUtc = DateTime.UtcNow,
                ExpiresUtc = DateTime.UtcNow.AddDays(30),
                UpdatedUtc = DateTime.UtcNow,
            };
            Proposals.Seed(Proposal, seedItems);

            var options = new StaticOptionsMonitor<ContentStudioAiJobsOptions>(new ContentStudioAiJobsOptions
            {
                RequireFourEyes = requireFourEyes,
                AppliedValueRetentionDays = 180,
            });

            Cultures = new FakeCultureCatalog { AllowAllCulturesSentinel = true };
            Cultures.Cultures["en"] = "en";

            Decisions = new ProposalService(
                Proposals,
                Jobs,
                Access,
                ContentReader,
                new StubSchema("fp-1"),
                Mappings,
                options,
                cultures: Cultures);

            Apply = new ProposalApplyService(
                Proposals,
                Applies,
                Jobs,
                Access,
                ContentReader,
                new StubSchema("fp-1"),
                Mappings,
                DraftWriter,
                Health,
                options,
                NullLogger<ProposalApplyService>.Instance,
                cultures: Cultures);

            Revert = new ProposalRevertService(
                Applies,
                Proposals,
                Jobs,
                Access,
                ContentReader,
                DraftWriter,
                Health,
                options,
                NullLogger<ProposalRevertService>.Instance,
                cultures: Cultures);

            _ = OtherSite;
        }

        public InMemoryGenerationJobStore Jobs { get; }
        public InMemoryProposalStore Proposals { get; }
        public InMemoryApplyStore Applies { get; }
        public FakeAccessService Access { get; }
        public FakeCultureCatalog Cultures { get; }
        public FakeUser Reviewer { get; }
        public FakeUser RequesterUser { get; }
        public FakeDraftWriter DraftWriter { get; }
        public FakeHealth Health { get; }
        public MutableContentReader ContentReader { get; }
        public ProposalDto Proposal { get; set; }
        public ProposalItemDto AcceptedItem { get; }
        public ProposalItemDto? SecondItem { get; }
        public ProposalService Decisions { get; }
        public ProposalApplyService Apply { get; }
        public ProposalRevertService Revert { get; }
        public StubMappings Mappings { get; }
    }

    private sealed class FakeDraftWriter : IContentStudioDraftWriter
    {
        public List<ContentUpdateModel> Calls { get; } = [];
        public bool FailNext { get; set; }
        public string NextVersionId { get; set; } = "v2";

        public Task<ContentStudioDraftWriteResult> UpdateDraftAsync(
            Guid contentKey,
            ContentUpdateModel updateModel,
            Guid userKey,
            CancellationToken cancellationToken = default)
        {
            Calls.Add(updateModel);
            if (FailNext)
            {
                FailNext = false;
                return Task.FromResult(new ContentStudioDraftWriteResult
                {
                    Success = false,
                    FailureKind = "forced-failure",
                    FailureMessage = "Forced draft failure",
                });
            }

            string version = NextVersionId;
            return Task.FromResult(new ContentStudioDraftWriteResult
            {
                Success = true,
                AfterContentVersionId = version,
            });
        }
    }

    private sealed class FakeHealth : IContentHealthAssessmentService
    {
        public int AssessCount { get; private set; }

        public Task<ContentHealthAssessment?> AssessAsync(
            IUser user,
            Guid contentKey,
            string assessmentScope,
            string? culture,
            CancellationToken cancellationToken = default)
        {
            AssessCount++;
            return Task.FromResult<ContentHealthAssessment?>(null);
        }

        public Task<ContentHealthAssessmentPage> AssessPageAsync(
            IUser user,
            ContentHealthQuery query,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<ContentHealthSummary> SummarizeAsync(
            IUser user,
            ContentHealthQuery query,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
    }

    private sealed class MutableContentReader : IGenerationContentReader
    {
        public MutableContentReader(
            Guid contentKey,
            Guid contentTypeKey,
            string contentVersionId,
            Dictionary<string, string?> values)
        {
            ContentKey = contentKey;
            ContentTypeKey = contentTypeKey;
            ContentVersionId = contentVersionId;
            Values = values;
        }

        public Guid ContentKey { get; }
        public Guid ContentTypeKey { get; }
        public string ContentVersionId { get; set; }
        public Dictionary<string, string?> Values { get; }

        public Task<GenerationContentSnapshot?> GetAsync(
            Guid contentKey,
            string? culture,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<GenerationContentSnapshot?>(new GenerationContentSnapshot
            {
                ContentKey = ContentKey,
                ContentTypeKey = ContentTypeKey,
                ContentTypeAlias = "home",
                ContentVersionId = ContentVersionId,
                UpdateUtc = DateTime.UtcNow,
                IsExcluded = false,
                PropertyValues = new Dictionary<string, string?>(Values, StringComparer.OrdinalIgnoreCase),
            });
    }

    private sealed class StubSchema(string fingerprint) : ISchemaDiscoveryService
    {
        public Task<SchemaSnapshot> GetSnapshotAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(new SchemaSnapshot
            {
                Fingerprint = fingerprint,
                GeneratedUtc = DateTimeOffset.UtcNow,
                DocumentTypes = [],
                ElementTypes = [],
                Cultures = ["en"],
                Coverage = new CapabilityCoverage
                {
                    PropertyCount = 0,
                    SupportedCount = 0,
                    UnsupportedCount = 0,
                    UnknownCount = 0,
                },
            });
    }

    private sealed class StubMappings(int revision) : ISemanticMappingService
    {
        private static readonly Guid StableMappingId = Guid.Parse("dddddddd-dddd-dddd-dddd-dddddddddddd");
        private static readonly Guid StablePropertyTypeKey = Guid.Parse("eeeeeeee-eeee-eeee-eeee-eeeeeeeeeeee");

        public int Revision { get; set; } = revision;

        public IReadOnlyList<SemanticMappingView> BuildMappings(
            Guid contentTypeKey,
            Guid siteRootKey,
            string? culture) =>
        [
            new SemanticMappingView
            {
                Id = StableMappingId,
                SiteRootKey = siteRootKey,
                ScopeKind = "Site",
                ContentTypeKey = contentTypeKey,
                ContentTypeAlias = "home",
                Culture = culture ?? string.Empty,
                Role = SemanticRole.PageHeading,
                Disposition = "Mapped",
                PropertyTypeKey = StablePropertyTypeKey,
                PropertyAlias = "pageTitle",
                Source = "Explicit",
                BindingFingerprint = "bind-1",
                Status = "Valid",
                Revision = Revision,
                Confidence = "explicit",
                IsWriteEligible = true,
            },
        ];

        public int EffectiveRevision(Guid contentTypeKey, Guid siteRootKey, string? culture) =>
            EffectiveMappingFingerprint.ComputeRevision(
                contentTypeKey,
                siteRootKey,
                culture,
                BuildMappings(contentTypeKey, siteRootKey, culture));

        public Task<SemanticEffectiveMappingsResponse> GetEffectiveAsync(
            Guid contentTypeKey,
            Guid siteRootKey,
            string? culture,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(new SemanticEffectiveMappingsResponse
            {
                SiteRootKey = siteRootKey,
                ContentTypeKey = contentTypeKey,
                ContentTypeAlias = "home",
                Culture = culture,
                DriftCount = 0,
                Mappings = BuildMappings(contentTypeKey, siteRootKey, culture),
            });

        public Task<IReadOnlyList<SemanticSuggestionView>> GetSuggestionsAsync(Guid contentTypeKey, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<SemanticSuggestionView>>([]);
        public Task<IReadOnlyList<SemanticSuggestionView>> GetSuggestionsAsync(Guid contentTypeKey, Guid siteRootKey, string? culture, bool includeAlreadyDecided = false, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<SemanticSuggestionView>>([]);
        public Task<SemanticMappingView> CreateAsync(SemanticMappingWriteRequest request, Guid actorKey, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
        public Task<SemanticMappingView> UpdateAsync(Guid id, SemanticMappingWriteRequest request, Guid actorKey, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
        public Task DeleteAsync(Guid id, int expectedRevision, Guid actorKey, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;
        public Task<SemanticMappingView> PromoteSuggestionAsync(SemanticMappingWriteRequest request, Guid actorKey, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
        public Task<SemanticBulkPromoteResult> PromoteSuggestionsBulkAsync(SemanticBulkPromoteRequest request, Guid actorKey, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
        public Task<SemanticMappingView> ReconfirmAsync(Guid id, int expectedRevision, Guid actorKey, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
        public Task<IReadOnlyList<SemanticGuidanceView>> ListGuidanceAsync(Guid? siteRootKey, Guid? contentTypeKey, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<SemanticGuidanceView>>([]);
        public Task<SemanticGuidanceView> CreateGuidanceAsync(SemanticGuidanceWriteRequest request, Guid actorKey, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
        public Task<SemanticGuidanceView> UpdateGuidanceAsync(Guid id, SemanticGuidanceWriteRequest request, Guid actorKey, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
        public Task DeleteGuidanceAsync(Guid id, int expectedRevision, Guid actorKey, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;
        public Task<SemanticMappingExportDocument> ExportAsync(Guid? siteRootKey, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
        public Task<SemanticImportPreviewResult> PreviewImportAsync(SemanticMappingExportDocument document, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
        public Task<SemanticImportApplyResult> ApplyImportAsync(SemanticMappingExportDocument document, Guid actorKey, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
        public Task<Guid?> GetMappingSiteRootKeyAsync(Guid id, CancellationToken cancellationToken = default) =>
            Task.FromResult<Guid?>(null);
        public Task<Guid?> GetGuidanceSiteRootKeyAsync(Guid id, CancellationToken cancellationToken = default) =>
            Task.FromResult<Guid?>(null);
        public ContentTypeProfile? FindType(SchemaSnapshot schema, Guid contentTypeKey) => null;
    }
}
