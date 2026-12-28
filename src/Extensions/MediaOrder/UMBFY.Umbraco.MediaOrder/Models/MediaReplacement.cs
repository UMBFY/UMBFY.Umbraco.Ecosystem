namespace UMBFY.Umbraco.MediaOrder.Models;

public sealed class MediaReplacementResult
{
    public required Guid MediaKey { get; init; }

    public required bool Success { get; init; }

    public string? ErrorCode { get; init; }

    public string? Detail { get; init; }
}

public static class MediaReplacementError
{
    public const string NotFound = "NotFound";
    public const string Unauthorized = "Unauthorized";
    public const string EmptyFile = "EmptyFile";
    public const string FileTooLarge = "FileTooLarge";
    public const string InvalidExtension = "InvalidExtension";
    public const string TypeMismatch = "TypeMismatch";
    public const string Exception = "Exception";
}
