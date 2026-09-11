using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using UMBFY.Ecosystem.Application.Abstractions;
using UMBFY.Ecosystem.Infrastructure.Options;

namespace UMBFY.Ecosystem.Infrastructure.Attachments;

public sealed class FileSupportAttachmentStore : ISupportAttachmentStore
{
    private readonly string _root;

    public FileSupportAttachmentStore(IHostEnvironment environment, IOptions<EcosystemDbOptions> options)
    {
        ArgumentNullException.ThrowIfNull(environment);
        ArgumentNullException.ThrowIfNull(options);
        string relative = string.IsNullOrWhiteSpace(options.Value.AttachmentsPath)
            ? "Data/attachments"
            : options.Value.AttachmentsPath;
        _root = Path.GetFullPath(Path.Combine(environment.ContentRootPath, relative));
        Directory.CreateDirectory(_root);
    }

    public FileSupportAttachmentStore(string rootPath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(rootPath);
        _root = Path.GetFullPath(rootPath);
        Directory.CreateDirectory(_root);
    }

    public async Task<string> SaveAsync(
        Guid submissionId,
        string originalFileName,
        string contentType,
        Stream content,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(originalFileName);
        ArgumentException.ThrowIfNullOrWhiteSpace(contentType);
        ArgumentNullException.ThrowIfNull(content);

        string safeName = Path.GetFileName(originalFileName);
        string storageKey = Path.Combine(submissionId.ToString("N"), $"{Guid.NewGuid():N}_{safeName}");
        string fullPath = Path.Combine(_root, storageKey);
        Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);

        await using FileStream stream = new(
            fullPath,
            FileMode.CreateNew,
            FileAccess.Write,
            FileShare.None,
            bufferSize: 81920,
            options: FileOptions.Asynchronous | FileOptions.SequentialScan);
        await content.CopyToAsync(stream, cancellationToken).ConfigureAwait(false);
        return storageKey.Replace('\\', '/');
    }

    public Task<Stream?> OpenReadAsync(string storageKey, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(storageKey);
        cancellationToken.ThrowIfCancellationRequested();
        string fullPath = Path.GetFullPath(Path.Combine(_root, storageKey));
        if (!fullPath.StartsWith(_root, StringComparison.OrdinalIgnoreCase) || !File.Exists(fullPath))
        {
            return Task.FromResult<Stream?>(null);
        }

        Stream stream = new FileStream(
            fullPath,
            FileMode.Open,
            FileAccess.Read,
            FileShare.Read,
            bufferSize: 81920,
            options: FileOptions.Asynchronous | FileOptions.SequentialScan);
        return Task.FromResult<Stream?>(stream);
    }
}
