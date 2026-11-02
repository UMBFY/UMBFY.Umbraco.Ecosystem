using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Hosting;
using UMBFY.Umbraco.Shared.Feedback;

namespace UMBFY.Umbraco.Hub.Persistence;

/// <summary>
/// Stores feedback attachments under umbraco/Data/UMBFY.Hub/attachments/{submissionId}/.
/// Max 3 files, 5MB each; png/jpg/jpeg/webp/pdf/txt only.
/// </summary>
public sealed class FileUmbfyAttachmentStore
{
    public const int MaxFilesPerSubmission = 3;
    public const long MaxBytesPerFile = 5 * 1024 * 1024;

    private static readonly HashSet<string> AllowedExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".png", ".jpg", ".jpeg", ".webp", ".pdf", ".txt",
    };

    private static readonly HashSet<string> AllowedContentTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        "image/png",
        "image/jpeg",
        "image/webp",
        "application/pdf",
        "text/plain",
    };

    private readonly string _attachmentsRoot;
    private readonly SemaphoreSlim _gate = new(1, 1);

    public FileUmbfyAttachmentStore(IHostEnvironment hostEnvironment)
    {
        ArgumentNullException.ThrowIfNull(hostEnvironment);
        _attachmentsRoot = UmbfyHubDataPaths.AttachmentsRoot(hostEnvironment.ContentRootPath);
    }

    public FileUmbfyAttachmentStore(string attachmentsRoot)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(attachmentsRoot);
        _attachmentsRoot = attachmentsRoot;
    }

    public async Task<IReadOnlyList<UmbfyFeedbackAttachmentMetadata>> SaveAsync(
        Guid submissionId,
        IReadOnlyList<IFormFile> files,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(files);
        if (files.Count == 0)
        {
            return [];
        }

        if (files.Count > MaxFilesPerSubmission)
        {
            throw new InvalidOperationException($"At most {MaxFilesPerSubmission} attachments are allowed.");
        }

        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            string submissionDir = Path.Combine(_attachmentsRoot, submissionId.ToString("N"));
            Directory.CreateDirectory(submissionDir);

            var results = new List<UmbfyFeedbackAttachmentMetadata>(files.Count);
            foreach (IFormFile file in files)
            {
                results.Add(await SaveOneAsync(submissionId, submissionDir, file, cancellationToken).ConfigureAwait(false));
            }

            return results;
        }
        finally
        {
            _gate.Release();
        }
    }

    private async Task<UmbfyFeedbackAttachmentMetadata> SaveOneAsync(
        Guid submissionId,
        string submissionDir,
        IFormFile file,
        CancellationToken cancellationToken)
    {
        if (file.Length <= 0)
        {
            throw new InvalidOperationException("Attachment is empty.");
        }

        if (file.Length > MaxBytesPerFile)
        {
            throw new InvalidOperationException($"Attachment exceeds {MaxBytesPerFile} bytes.");
        }

        string originalName = Path.GetFileName(file.FileName ?? string.Empty);
        if (string.IsNullOrWhiteSpace(originalName) || originalName.Contains("..", StringComparison.Ordinal))
        {
            throw new InvalidOperationException("Attachment file name is invalid.");
        }

        string extension = Path.GetExtension(originalName);
        if (!AllowedExtensions.Contains(extension))
        {
            throw new InvalidOperationException($"Attachment extension '{extension}' is not allowed.");
        }

        string contentType = string.IsNullOrWhiteSpace(file.ContentType) ? "application/octet-stream" : file.ContentType.Trim();
        if (!AllowedContentTypes.Contains(contentType))
        {
            throw new InvalidOperationException($"Attachment content type '{contentType}' is not allowed.");
        }

        // Cross-check extension vs declared MIME.
        if (!IsMimeCompatible(extension, contentType))
        {
            throw new InvalidOperationException("Attachment content type does not match file extension.");
        }

        string safeBase = SanitizeFileName(Path.GetFileNameWithoutExtension(originalName));
        string storedFileName = $"{Guid.NewGuid():N}_{safeBase}{extension.ToLowerInvariant()}";
        string fullPath = Path.Combine(submissionDir, storedFileName);
        string fullRoot = Path.GetFullPath(_attachmentsRoot);
        string fullTarget = Path.GetFullPath(fullPath);
        if (!fullTarget.StartsWith(fullRoot, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("Attachment path traversal was blocked.");
        }

        await using (FileStream stream = new(
            fullTarget,
            FileMode.CreateNew,
            FileAccess.Write,
            FileShare.None,
            bufferSize: 81920,
            options: FileOptions.Asynchronous | FileOptions.SequentialScan))
        {
            await file.CopyToAsync(stream, cancellationToken).ConfigureAwait(false);
            await stream.FlushAsync(cancellationToken).ConfigureAwait(false);
        }

        string relativePath = Path.Combine("attachments", submissionId.ToString("N"), storedFileName)
            .Replace('\\', '/');

        return new UmbfyFeedbackAttachmentMetadata
        {
            Id = Guid.NewGuid().ToString("N"),
            FileName = safeBase + extension.ToLowerInvariant(),
            ContentType = contentType,
            SizeBytes = file.Length,
            StoredPath = relativePath,
        };
    }

    private static bool IsMimeCompatible(string extension, string contentType) =>
        extension.ToLowerInvariant() switch
        {
            ".png" => contentType.Equals("image/png", StringComparison.OrdinalIgnoreCase),
            ".jpg" or ".jpeg" => contentType.Equals("image/jpeg", StringComparison.OrdinalIgnoreCase),
            ".webp" => contentType.Equals("image/webp", StringComparison.OrdinalIgnoreCase),
            ".pdf" => contentType.Equals("application/pdf", StringComparison.OrdinalIgnoreCase),
            ".txt" => contentType.Equals("text/plain", StringComparison.OrdinalIgnoreCase),
            _ => false,
        };

    private static string SanitizeFileName(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return "file";
        }

        Span<char> buffer = stackalloc char[Math.Min(name.Length, 64)];
        int written = 0;
        foreach (char c in name)
        {
            if (written >= buffer.Length)
            {
                break;
            }

            if (char.IsLetterOrDigit(c) || c is '-' or '_' or '.')
            {
                buffer[written++] = c;
            }
            else if (char.IsWhiteSpace(c))
            {
                buffer[written++] = '_';
            }
        }

        return written == 0 ? "file" : new string(buffer[..written]);
    }
}
