using System.Text.Json;
using UMBFY.Umbraco.ContentStudio.Persistence;
using UMBFY.Umbraco.ContentStudio.Persistence.Dtos;

namespace UMBFY.Umbraco.ContentStudio.BusinessDiscovery;

internal static class BusinessDiscoveryViewMapper
{
    public static BusinessDiscoveryProposalView ToProposalView(
        BusinessDiscoveryProposalDto proposal,
        IReadOnlyList<BusinessDiscoveryItemDto> items,
        bool canDecide,
        string? cultureForApplyTarget = null) =>
        new()
        {
            Id = proposal.Id,
            JobId = proposal.JobId,
            ProfileId = proposal.ProfileId,
            State = proposal.State,
            Revision = proposal.Revision,
            SiteRootKey = proposal.SiteRootKey,
            Culture = proposal.Culture,
            ApplyTarget = ResolveApplyTarget(cultureForApplyTarget ?? proposal.Culture),
            ApplyTargetCulture = ResolveApplyTargetCulture(cultureForApplyTarget ?? proposal.Culture),
            Scopes = ParseScopes(proposal.ScopesJson),
            CreatedUtc = proposal.CreatedUtc,
            ExpiresUtc = proposal.ExpiresUtc,
            CanDecide = canDecide,
            Suggestions = items.Select(i => new BusinessDiscoverySuggestionView
            {
                Id = i.Id,
                FieldPath = i.FieldPath,
                DocumentKind = i.DocumentKind,
                OperationType = i.OperationType,
                CurrentValue = i.CurrentValue,
                ProposedValue = i.ProposedValue,
                SourceIds = ParseGuidList(i.SourceIdsJson),
                ItemIds = ParseGuidList(i.ItemIdsJson),
                EvidenceClass = i.EvidenceClass,
                Reason = i.Reason,
                ValidationStatus = i.ValidationStatus,
                ReviewStatus = i.ReviewStatus,
                Revision = proposal.Revision,
            }).ToArray(),
        };

    private static string ResolveApplyTarget(string? culture) =>
        string.IsNullOrWhiteSpace(culture)
        || string.Equals(culture, ContentStudioPersistenceConstants.AllCulturesSentinel, StringComparison.Ordinal)
            ? "global"
            : "culture";

    private static string? ResolveApplyTargetCulture(string? culture) =>
        ResolveApplyTarget(culture) == "culture" ? culture : null;

    private static IReadOnlyList<string> ParseScopes(string json)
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

    private static IReadOnlyList<Guid> ParseGuidList(string json)
    {
        try
        {
            return JsonSerializer.Deserialize<Guid[]>(json) ?? [];
        }
        catch (JsonException)
        {
            return [];
        }
    }
}