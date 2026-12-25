using UMBFY.Umbraco.ContentStudio.BusinessDiscovery;
using UMBFY.Umbraco.ContentStudio.BusinessIntelligence;
using UMBFY.Umbraco.ContentStudio.Persistence.Dtos;
using Xunit;

namespace UMBFY.Umbraco.ContentStudio.Tests;

public sealed class BusinessDiscoveryReconcileAccuracyTests
{
    [Fact]
    public void UnrelatedRevisionAdvance_WithoutExpectedValue_DoesNotMarkApplied()
    {
        var proposalItem = ProposalItem(
            "business.company.companyName",
            BusinessDiscoveryOperationTypes.Set,
            proposed: "AfterCo");
        var applyItem = ApplyItem(proposalItem, BusinessDiscoveryApplyItemOutcomes.Staged, "AfterCo");
        var operation = Operation(expectedProfileRevision: 1, resultProfileRevision: 0);

        // Unrelated edit bumped the profile revision; companyName is still the baseline.
        var business = new BusinessDocument { Company = { CompanyName = "GlobalCo", LegalName = "OtherEdit" } };
        var brand = new BrandDocument();

        BusinessDiscoveryApplyService.VerifyAndAlignReconcileItems(
            operation,
            [applyItem],
            [proposalItem],
            business,
            brand,
            persistedProfileRevision: 2,
            persistedOverrideRevision: null);

        Assert.True(BusinessDiscoveryApplyService.RevisionAdvanced(
            operation,
            BusinessDiscoveryDocumentKinds.Business,
            persistedProfileRevision: 2,
            persistedOverrideRevision: null));
        Assert.Equal(BusinessDiscoveryApplyItemOutcomes.Conflict, applyItem.Outcome);
        Assert.Equal(BusinessDiscoveryItemStates.Conflict, proposalItem.ItemState);
        Assert.Contains("revision-advanced", applyItem.Detail, StringComparison.Ordinal);
    }

    [Fact]
    public void CultureOverride_InheritedBaselineMatch_DoesNotMarkApplied()
    {
        var proposalItem = ProposalItem(
            "business.company.companyName",
            BusinessDiscoveryOperationTypes.Set,
            proposed: "Localized");
        var applyItem = ApplyItem(proposalItem, BusinessDiscoveryApplyItemOutcomes.Staged, "Localized");
        var operation = Operation(expectedProfileRevision: 1, expectedOverrideRevision: 1);

        // Override lacks companyName; effective view would inherit "Localized" from baseline, but
        // reconciliation must inspect the override overlay itself.
        var overlayBusiness = new BusinessDocument { Company = { LegalName = "Kept" } };
        var overlayBrand = new BrandDocument();

        BusinessDiscoveryApplyService.VerifyAndAlignReconcileItems(
            operation,
            [applyItem],
            [proposalItem],
            overlayBusiness,
            overlayBrand,
            persistedProfileRevision: 1,
            persistedOverrideRevision: 2);

        Assert.Equal(BusinessDiscoveryApplyItemOutcomes.Conflict, applyItem.Outcome);
        Assert.Equal(BusinessDiscoveryItemStates.Conflict, proposalItem.ItemState);
    }

    [Fact]
    public void Append_MarksAppliedOnlyWhenCollectionContainsProposedEntry()
    {
        var proposalItem = ProposalItem(
            "business.company.categories",
            BusinessDiscoveryOperationTypes.Append,
            proposed: "SaaS");
        var applyItem = ApplyItem(proposalItem, BusinessDiscoveryApplyItemOutcomes.Staged, "SaaS");
        var operation = Operation(expectedProfileRevision: 1);

        var missing = new BusinessDocument
        {
            Company = { Categories = { "Consulting" } },
        };
        BusinessDiscoveryApplyService.VerifyAndAlignReconcileItems(
            operation,
            [applyItem],
            [proposalItem],
            missing,
            new BrandDocument(),
            persistedProfileRevision: 2,
            persistedOverrideRevision: null);
        Assert.Equal(BusinessDiscoveryApplyItemOutcomes.Conflict, applyItem.Outcome);

        applyItem.Outcome = BusinessDiscoveryApplyItemOutcomes.Staged;
        proposalItem.ItemState = BusinessDiscoveryItemStates.Accepted;
        var present = new BusinessDocument
        {
            Company = { Categories = { "Consulting", "SaaS" } },
        };
        BusinessDiscoveryApplyService.VerifyAndAlignReconcileItems(
            operation,
            [applyItem],
            [proposalItem],
            present,
            new BrandDocument(),
            persistedProfileRevision: 2,
            persistedOverrideRevision: null);
        Assert.Equal(BusinessDiscoveryApplyItemOutcomes.Applied, applyItem.Outcome);
        Assert.Equal(BusinessDiscoveryItemStates.Applied, proposalItem.ItemState);
    }

    [Fact]
    public void ClearMissing_MarksAppliedOnlyWhenCollectionEmpty()
    {
        var proposalItem = ProposalItem(
            "business.offerings.services",
            BusinessDiscoveryOperationTypes.ClearMissing,
            proposed: string.Empty);
        var applyItem = ApplyItem(proposalItem, BusinessDiscoveryApplyItemOutcomes.Staged, string.Empty);
        var operation = Operation(expectedProfileRevision: 1);

        var stillPresent = new BusinessDocument
        {
            Offerings = { Services = { new NamedBusinessItem { Name = "Legacy" } } },
        };
        BusinessDiscoveryApplyService.VerifyAndAlignReconcileItems(
            operation,
            [applyItem],
            [proposalItem],
            stillPresent,
            new BrandDocument(),
            persistedProfileRevision: 2,
            persistedOverrideRevision: null);
        Assert.Equal(BusinessDiscoveryApplyItemOutcomes.Conflict, applyItem.Outcome);

        applyItem.Outcome = BusinessDiscoveryApplyItemOutcomes.Staged;
        proposalItem.ItemState = BusinessDiscoveryItemStates.Accepted;
        var cleared = new BusinessDocument { Offerings = { Services = { } } };
        BusinessDiscoveryApplyService.VerifyAndAlignReconcileItems(
            operation,
            [applyItem],
            [proposalItem],
            cleared,
            new BrandDocument(),
            persistedProfileRevision: 2,
            persistedOverrideRevision: null);
        Assert.Equal(BusinessDiscoveryApplyItemOutcomes.Applied, applyItem.Outcome);
    }

    [Fact]
    public void FieldPathApplier_VerifiesAppendAndClearMembership()
    {
        var business = new BusinessDocument
        {
            Company = { Categories = { "A" } },
            Offerings = { Products = { new NamedBusinessItem { Name = "P1" } } },
        };
        var brand = new BrandDocument();

        Assert.True(BusinessDiscoveryFieldPathApplier.TryVerifyMutationApplied(
            business,
            brand,
            "business.company.categories",
            BusinessDiscoveryOperationTypes.Append,
            "A"));
        Assert.False(BusinessDiscoveryFieldPathApplier.TryVerifyMutationApplied(
            business,
            brand,
            "business.company.categories",
            BusinessDiscoveryOperationTypes.Append,
            "Missing"));
        Assert.False(BusinessDiscoveryFieldPathApplier.TryVerifyMutationApplied(
            business,
            brand,
            "business.offerings.products",
            BusinessDiscoveryOperationTypes.ClearMissing,
            string.Empty));

        business.Offerings.Products.Clear();
        Assert.True(BusinessDiscoveryFieldPathApplier.TryVerifyMutationApplied(
            business,
            brand,
            "business.offerings.products",
            BusinessDiscoveryOperationTypes.ClearMissing,
            string.Empty));
    }

    private static BusinessDiscoveryItemDto ProposalItem(string fieldPath, string operationType, string proposed) =>
        new()
        {
            Id = Guid.NewGuid(),
            ProposalId = Guid.NewGuid(),
            FieldPath = fieldPath,
            DocumentKind = fieldPath.StartsWith("brand.", StringComparison.Ordinal)
                ? BusinessDiscoveryDocumentKinds.Brand
                : BusinessDiscoveryDocumentKinds.Business,
            OperationType = operationType,
            CurrentValue = null,
            ProposedValue = proposed,
            SourceIdsJson = "[]",
            ItemIdsJson = "[]",
            EvidenceClass = BusinessDiscoveryEvidenceClass.SourceSupported,
            Reason = "test",
            ValidationStatus = BusinessDiscoveryValidationStatus.Valid,
            ReviewStatus = BusinessDiscoveryItemStates.Accepted,
            ItemState = BusinessDiscoveryItemStates.Accepted,
            SortOrder = 0,
        };

    private static BusinessDiscoveryApplyItemDto ApplyItem(
        BusinessDiscoveryItemDto proposalItem,
        string outcome,
        string expected) =>
        new()
        {
            Id = Guid.NewGuid(),
            ApplyId = Guid.NewGuid(),
            ProposalItemId = proposalItem.Id,
            FieldPath = proposalItem.FieldPath,
            DocumentKind = proposalItem.DocumentKind,
            Outcome = outcome,
            ExpectedValue = expected,
        };

    private static BusinessDiscoveryApplyDto Operation(
        int expectedProfileRevision,
        int resultProfileRevision = 0,
        int expectedOverrideRevision = 0) =>
        new()
        {
            Id = Guid.NewGuid(),
            ProposalId = Guid.NewGuid(),
            ProfileId = Guid.NewGuid(),
            State = BusinessDiscoveryApplyStates.NeedsReconciliation,
            BusinessOutcome = BusinessDiscoveryApplyDocumentOutcomes.NotAttempted,
            BrandOutcome = BusinessDiscoveryApplyDocumentOutcomes.NotAttempted,
            CultureOverrideOutcome = BusinessDiscoveryApplyDocumentOutcomes.NotAttempted,
            ExpectedProfileRevision = expectedProfileRevision,
            ResultProfileRevision = resultProfileRevision,
            ExpectedOverrideRevision = expectedOverrideRevision,
            IdempotencyKey = Guid.NewGuid().ToString("N"),
            CreatedUtc = DateTime.UtcNow,
            UpdatedUtc = DateTime.UtcNow,
        };
}
