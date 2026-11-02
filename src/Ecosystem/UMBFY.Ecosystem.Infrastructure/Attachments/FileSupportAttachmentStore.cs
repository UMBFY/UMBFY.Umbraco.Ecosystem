using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using UMBFY.Ecosystem.Application.Abstractions;
using UMBFY.Ecosystem.Application.Services;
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

        long? knownLength = content.CanSeek ? content.Length : null;
        SupportAttachmentValidator.Validate(originalFileName, contentType, knownLength);

        string safeName = Path.GetFileName(originalFileName);
        string storageKey = Path.Combine(submissionId.ToString("N"), $"{Guid.NewGuid():N}{Path.GetExtension(safeName)}");
        string fullPath = Path.GetFullPath(Path.Combine(_root, storageKey));
        if (!fullPath.StartsWith(_root, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("Attachment storage path is invalid.");
        }

        Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);

        await using FileStream stream = new(
            fullPath,
            FileMode.CreateNew,
            FileAccess.Write,
            FileShare.None,
            bufferSize: 81920,
            options: FileOptions.Asynchronous | FileOptions.SequentialScan);

        long written = 0;
        var buffer = new byte[81920];
        while (true)
        {
            int read = await content.ReadAsync(buffer.AsMemory(0, buffer.Length), cancellationToken)
                .ConfigureAwait(false);
            if (read == 0)
            {
                break;
            }

            written += read;
            if (written > SupportAttachmentValidator.MaxBytes)
            {
                stream.Close();
                File.Delete(fullPath);
                throw new InvalidOperationException(
                    $"Attachment exceeds the {SupportAttachmentValidator.MaxBytes} byte limit.");
            }

            await stream.WriteAsync(buffer.AsMemory(0, read), cancellationToken).ConfigureAwait(false);
        }

        return storageKey.Replace('\\', '/');
    }

    public Task<Stream?> OpenReadAsync(string storageKey, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(storageKey);
        cancellationToken.ThrowIfCancellationRequested();

        if (storageKey.Contains("..", StringComparison.Ordinal)
            || Path.IsPathRooted(storageKey)
            || storageKey.Contains(':'))
        {
            return Task.FromResult<Stream?>(null);
        }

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
