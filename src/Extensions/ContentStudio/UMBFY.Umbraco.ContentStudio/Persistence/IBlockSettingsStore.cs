using UMBFY.Umbraco.ContentStudio.Persistence.Dtos;

namespace UMBFY.Umbraco.ContentStudio.Persistence;

public interface IBlockSettingsStore
{
    Task<IReadOnlyList<BlockSettingsDto>> ListAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Stores the settings, or removes the row when <paramref name="settings"/> is null. Revision 0 expects that there is no row
    /// yet. False when somebody else changed it first.
    /// </summary>
    Task<bool> SaveAsync(
        Guid contentTypeKey,
        BlockSettingsDto? settings,
        int expectedRevision,
        SemanticAuditDto audit,
        CancellationToken cancellationToken = default);
}
