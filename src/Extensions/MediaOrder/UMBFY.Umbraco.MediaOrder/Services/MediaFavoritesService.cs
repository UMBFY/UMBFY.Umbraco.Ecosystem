using Microsoft.Extensions.Options;
using UMBFY.Umbraco.MediaOrder.Authorization;
using UMBFY.Umbraco.MediaOrder.Persistence;
using UMBFY.Umbraco.MediaOrder.Persistence.Dtos;
using Umbraco.Cms.Core.Models.Membership;

namespace UMBFY.Umbraco.MediaOrder.Services;

public sealed class MediaFavoritesService : IMediaFavoritesService
{
    private readonly IMediaFavoriteStore _store;
    private readonly IMediaOrderAuthorizationService _authorization;
    private readonly MediaOrderOptions _options;

    public MediaFavoritesService(
        IMediaFavoriteStore store,
        IMediaOrderAuthorizationService authorization,
        IOptions<MediaOrderOptions> options)
    {
        _store = store;
        _authorization = authorization;
        _options = options.Value;
    }

    public async Task<bool> AddAsync(IUser user, Guid mediaKey, CancellationToken cancellationToken = default)
    {
        if (!_options.FavoritesEnabled || mediaKey == Guid.Empty)
            return false;

        if (!await _authorization.CanAccessMediaAsync(user, mediaKey, cancellationToken).ConfigureAwait(false))
            return false;

        await _store.AddAsync(user.Key, mediaKey, cancellationToken).ConfigureAwait(false);
        return true;
    }

    public async Task<bool> RemoveAsync(IUser user, Guid mediaKey, CancellationToken cancellationToken = default)
    {
        if (mediaKey == Guid.Empty)
            return false;

        await _store.RemoveAsync(user.Key, mediaKey, cancellationToken).ConfigureAwait(false);
        return true;
    }

    public async Task<bool> IsFavoriteAsync(IUser user, Guid mediaKey, CancellationToken cancellationToken = default)
    {
        if (!_options.FavoritesEnabled || mediaKey == Guid.Empty)
            return false;

        return await _store.IsFavoriteAsync(user.Key, mediaKey, cancellationToken).ConfigureAwait(false);
    }

    public async Task<(IReadOnlyList<Guid> MediaKeys, long Total)> ListAsync(
        IUser user,
        int skip,
        int take,
        CancellationToken cancellationToken = default)
    {
        if (!_options.FavoritesEnabled)
            return ([], 0);

        take = Math.Clamp(take <= 0 ? _options.MaxPageSize : take, 1, _options.MaxPageSize);
        (IReadOnlyList<MediaFavoriteDto> items, long total) =
            await _store.ListByUserAsync(user.Key, Math.Max(0, skip), take, cancellationToken).ConfigureAwait(false);

        IReadOnlyList<Guid> candidateKeys = items.Select(i => i.MediaKey).ToArray();
        IReadOnlyList<Guid> authorized = await _authorization
            .FilterAuthorizedMediaKeysAsync(user, candidateKeys, cancellationToken)
            .ConfigureAwait(false);

        var authorizedSet = authorized.ToHashSet();
        IReadOnlyList<Guid> filtered = candidateKeys.Where(authorizedSet.Contains).ToArray();
        return (filtered, total);
    }
}
