using UMBFY.Umbraco.ContentStudio.Persistence;
using UMBFY.Umbraco.ContentStudio.Persistence.Dtos;

namespace UMBFY.Umbraco.ContentStudio.Tests.Helpers;

internal sealed class InMemoryBlockSettingsStore : IBlockSettingsStore
{
    private readonly Dictionary<Guid, BlockSettingsDto> _rows = [];

    public Task<IReadOnlyList<BlockSettingsDto>> ListAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<BlockSettingsDto>>([.. _rows.Values]);

    public Task<bool> SaveAsync(
        Guid contentTypeKey, BlockSettingsDto? settings, int expectedRevision, SemanticAuditDto audit, CancellationToken cancellationToken = default)
    {
        if ((_rows.GetValueOrDefault(contentTypeKey)?.Revision ?? 0) != expectedRevision)
            return Task.FromResult(false);
        if (settings is null)
            _rows.Remove(contentTypeKey);
        else
            _rows[contentTypeKey] = settings;
        return Task.FromResult(true);
    }
}
