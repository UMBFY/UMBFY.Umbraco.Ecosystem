namespace UMBFY.Umbraco.MediaOrder.Import;

/// <summary>Read-only view of the media tree and media types used to plan an import.</summary>
public interface IMediaImportTreeReader
{
    /// <summary>Destination folder, or null when it does not exist or is in the recycle bin.</summary>
    Task<ImportNode?> GetNodeAsync(Guid key, CancellationToken cancellationToken);

    /// <summary>Children of a folder (null = Media root).</summary>
    Task<IReadOnlyList<ImportNode>> GetChildrenAsync(Guid? parentKey, CancellationToken cancellationToken);

    /// <summary>A folder media type allowed under <paramref name="parentTypeKey"/> (null = root), or null.</summary>
    Task<ImportMediaType?> GetFolderTypeAsync(Guid? parentTypeKey, CancellationToken cancellationToken);

    /// <summary>The media type a file with <paramref name="extension"/> becomes under the parent, or null.</summary>
    Task<ImportMediaType?> GetFileTypeAsync(Guid? parentTypeKey, string extension, CancellationToken cancellationToken);
}

public sealed record ImportNode(Guid Key, string Name, string? Path, Guid TypeKey, bool IsFolder);

public sealed record ImportMediaType(Guid Key, string Alias, string Name);
