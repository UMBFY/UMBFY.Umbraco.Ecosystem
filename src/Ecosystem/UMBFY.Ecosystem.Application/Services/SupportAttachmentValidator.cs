namespace UMBFY.Ecosystem.Application.Services;

/// <summary>Bounded attachment validation shared by store implementations.</summary>
public static class SupportAttachmentValidator
{
    public const int MaxAttachmentsPerSubmission = 5;
    public const long MaxBytes = 5 * 1024 * 1024;

    private static readonly HashSet<string> AllowedExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".png", ".jpg", ".jpeg", ".gif", ".webp", ".txt", ".log", ".json", ".pdf", ".md",
    };

    private static readonly HashSet<string> AllowedContentTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        "image/png",
        "image/jpeg",
        "image/gif",
        "image/webp",
        "text/plain",
        "application/json",
        "application/pdf",
        "text/markdown",
        "text/x-log",
    };

    private static readonly HashSet<string> BlockedExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".exe", ".dll", ".bat", ".cmd", ".ps1", ".sh", ".com", ".msi", ".js", ".vbs", ".scr", ".apk",
    };

    public static void Validate(string originalFileName, string contentType, long? knownLength)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(originalFileName);
        ArgumentException.ThrowIfNullOrWhiteSpace(contentType);

        if (originalFileName.Contains("..", StringComparison.Ordinal)
            || originalFileName.Contains('/')
            || originalFileName.Contains('\\')
            || Path.IsPathRooted(originalFileName))
        {
            throw new InvalidOperationException("Attachment file name is invalid.");
        }

        string safeName = Path.GetFileName(originalFileName);
        if (string.IsNullOrWhiteSpace(safeName) || !string.Equals(safeName, originalFileName, StringComparison.Ordinal))
        {
            throw new InvalidOperationException("Attachment file name is invalid.");
        }

        string extension = Path.GetExtension(safeName);
        if (string.IsNullOrWhiteSpace(extension)
            || BlockedExtensions.Contains(extension)
            || !AllowedExtensions.Contains(extension))
        {
            throw new InvalidOperationException("Attachment file type is not allowed.");
        }

        string mediaType = contentType.Split(';', 2)[0].Trim();
        if (!AllowedContentTypes.Contains(mediaType))
        {
            throw new InvalidOperationException("Attachment content type is not allowed.");
        }

        if (knownLength is > MaxBytes)
        {
            throw new InvalidOperationException($"Attachment exceeds the {MaxBytes} byte limit.");
        }
    }
}
