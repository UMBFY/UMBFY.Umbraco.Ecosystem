using UMBFY.Umbraco.EnvironmentManager.Domain.Environments;
using UMBFY.Umbraco.EnvironmentManager.Domain.Snapshots;

namespace UMBFY.Umbraco.EnvironmentManager.Contracts;

/// <summary>Brings the files of a content or media item to the target before the item itself is applied.</summary>
public interface IContentFileTransfer
{
    /// <remarks>Files in <paramref name="alreadyThere"/>, which the target has for this item, are not sent again.</remarks>
    /// <returns>Null when every file is on the target, otherwise why not.</returns>
    Task<string?> TransferAsync(
        ManagedEnvironment source,
        ManagedEnvironment target,
        SnapshotItem item,
        IReadOnlyList<ContentPayloadFile> alreadyThere,
        CancellationToken cancellationToken = default);
}
