using UMBFY.Umbraco.ContentStudio.Authorization;
using UMBFY.Umbraco.ContentStudio.Persistence;
using UMBFY.Umbraco.ContentStudio.Persistence.Dtos;
using Umbraco.Cms.Core.Models.Membership;

namespace UMBFY.Umbraco.ContentStudio.Proposals;

public sealed class ProposalService : IProposalService
{
    private readonly IProposalStore _store;
    private readonly IContentStudioAccessService _access;

    public ProposalService(IProposalStore store, IContentStudioAccessService access)
    {
        _store = store ?? throw new ArgumentNullException(nameof(store));
        _access = access ?? throw new ArgumentNullException(nameof(access));
    }

    public async Task<ProposalView?> GetAuthorizedAsync(Guid id, IUser user, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(user);
        ProposalDto? proposal = await _store.GetAsync(id, cancellationToken).ConfigureAwait(false);
        if (proposal is null)
            return null;
        if (!await CanViewAsync(user, proposal, cancellationToken).ConfigureAwait(false))
            return null;

        IReadOnlyList<ProposalItemDto> items = await _store.ListItemsAsync(id, cancellationToken).ConfigureAwait(false);
        return ToView(proposal, items);
    }

    public async Task<ProposalListView> ListAuthorizedAsync(
        IUser user,
        Guid? siteRootKey,
        Guid? contentKey,
        string? state,
        int skip,
        int take,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(user);
        take = Math.Clamp(take <= 0 ? 20 : take, 1, 100);
        skip = Math.Max(0, skip);

        if (siteRootKey is Guid site && site != Guid.Empty
            && !await _access.CanBrowseAsync(user, site, cancellationToken).ConfigureAwait(false))
        {
            return new ProposalListView { Items = [], Total = 0, Skip = skip, Take = take };
        }

        if (contentKey is Guid content && content != Guid.Empty
            && !await _access.CanBrowseAsync(user, content, cancellationToken).ConfigureAwait(false))
        {
            return new ProposalListView { Items = [], Total = 0, Skip = skip, Take = take };
        }

        var query = new ProposalListQuery
        {
            SiteRootKey = siteRootKey,
            ContentKey = contentKey,
            State = string.IsNullOrWhiteSpace(state) ? ProposalStates.ReadyForReview : state,
            Skip = skip,
            Take = take,
        };

        ProposalListResult result = await _store.ListAsync(query, cancellationToken).ConfigureAwait(false);
        List<ProposalSummaryView> views = [];
        foreach (ProposalDto proposal in result.Items)
        {
            if (!await CanViewAsync(user, proposal, cancellationToken).ConfigureAwait(false))
                continue;

            IReadOnlyList<ProposalItemDto> items =
                await _store.ListItemsAsync(proposal.Id, cancellationToken).ConfigureAwait(false);
            views.Add(new ProposalSummaryView
            {
                Id = proposal.Id,
                JobId = proposal.JobId,
                State = proposal.State,
                SiteRootKey = proposal.SiteRootKey,
                ContentKey = proposal.ContentKey,
                Culture = proposal.Culture,
                CreatedUtc = proposal.CreatedUtc,
                ExpiresUtc = proposal.ExpiresUtc,
                ItemCount = items.Count,
            });
        }

        return new ProposalListView
        {
            Items = views,
            Total = views.Count,
            Skip = skip,
            Take = take,
        };
    }

    private async Task<bool> CanViewAsync(IUser user, ProposalDto proposal, CancellationToken cancellationToken) =>
        await _access.CanBrowseAsync(user, proposal.ContentKey, cancellationToken).ConfigureAwait(false)
        || await _access.CanBrowseAsync(user, proposal.SiteRootKey, cancellationToken).ConfigureAwait(false);

    private static ProposalView ToView(ProposalDto proposal, IReadOnlyList<ProposalItemDto> items) =>
        new()
        {
            Id = proposal.Id,
            JobId = proposal.JobId,
            State = proposal.State,
            Revision = proposal.Revision,
            SiteRootKey = proposal.SiteRootKey,
            ContentKey = proposal.ContentKey,
            Culture = proposal.Culture,
            ContentVersionId = proposal.ContentVersionId,
            SchemaFingerprint = proposal.SchemaFingerprint,
            MappingRevision = proposal.MappingRevision,
            PromptTemplateVersion = proposal.PromptTemplateVersion,
            ProviderId = proposal.ProviderId,
            ModelId = proposal.ModelId,
            CorrelationId = proposal.CorrelationId,
            CreatedUtc = proposal.CreatedUtc,
            ExpiresUtc = proposal.ExpiresUtc,
            Items = items.Select(i => new ProposalItemView
            {
                Id = i.Id,
                Role = i.Role,
                PropertyTypeKey = i.PropertyTypeKey,
                PropertyAlias = i.PropertyAlias,
                Culture = i.Culture,
                EditorKind = i.EditorKind,
                BindingFingerprint = i.BindingFingerprint,
                BeforeValueHash = i.BeforeValueHash,
                BeforeValue = i.BeforeValue,
                ProposedValue = i.ProposedValue,
                ItemState = i.ItemState,
                UnsupportedReason = string.IsNullOrEmpty(i.UnsupportedReason) ? null : i.UnsupportedReason,
                Rationale = string.IsNullOrEmpty(i.Rationale) ? null : i.Rationale,
                SortOrder = i.SortOrder,
            }).ToArray(),
        };
}
