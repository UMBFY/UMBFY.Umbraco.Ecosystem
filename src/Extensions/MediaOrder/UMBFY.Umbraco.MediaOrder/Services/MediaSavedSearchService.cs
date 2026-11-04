using UMBFY.Umbraco.MediaOrder.Persistence;
using UMBFY.Umbraco.MediaOrder.Persistence.Dtos;
using Umbraco.Cms.Core.Models.Membership;

namespace UMBFY.Umbraco.MediaOrder.Services;

public sealed class MediaSavedSearchService : IMediaSavedSearchService
{
    private const int MaxNameLength = 120;

    private readonly IMediaSavedSearchStore _store;

    public MediaSavedSearchService(IMediaSavedSearchStore store)
    {
        _store = store;
    }

    public Task<MediaSavedSearchDto> CreateAsync(
        IUser user,
        string name,
        string definitionJson,
        CancellationToken cancellationToken = default)
    {
        var dto = new MediaSavedSearchDto
        {
            SearchKey = Guid.NewGuid(),
            UserKey = user.Key,
            Name = Normalize(name),
            DefinitionJson = NormalizeDefinition(definitionJson),
        };

        return _store.CreateAsync(dto, cancellationToken);
    }

    public Task<bool> UpdateAsync(
        IUser user,
        Guid searchKey,
        string name,
        string definitionJson,
        CancellationToken cancellationToken = default)
    {
        var dto = new MediaSavedSearchDto
        {
            SearchKey = searchKey,
            UserKey = user.Key,
            Name = Normalize(name),
            DefinitionJson = NormalizeDefinition(definitionJson),
        };

        return _store.UpdateAsync(dto, cancellationToken);
    }

    public Task<bool> DeleteAsync(IUser user, Guid searchKey, CancellationToken cancellationToken = default) =>
        _store.DeleteAsync(searchKey, user.Key, cancellationToken);

    public Task<MediaSavedSearchDto?> GetAsync(IUser user, Guid searchKey, CancellationToken cancellationToken = default) =>
        _store.GetAsync(searchKey, user.Key, cancellationToken);

    public Task<IReadOnlyList<MediaSavedSearchDto>> ListAsync(IUser user, CancellationToken cancellationToken = default) =>
        _store.ListByUserAsync(user.Key, cancellationToken);

    private static string Normalize(string name)
    {
        string trimmed = (name ?? string.Empty).Trim();
        if (trimmed.Length == 0)
            trimmed = "Untitled search";

        return trimmed.Length > MaxNameLength ? trimmed[..MaxNameLength] : trimmed;
    }

    private static string NormalizeDefinition(string? definitionJson) =>
        string.IsNullOrWhiteSpace(definitionJson) ? "{}" : definitionJson.Trim();
}
