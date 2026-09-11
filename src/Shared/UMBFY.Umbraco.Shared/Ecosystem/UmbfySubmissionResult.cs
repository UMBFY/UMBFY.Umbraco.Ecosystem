namespace UMBFY.Umbraco.Shared.Ecosystem;

/// <summary>Result of an optional Ecosystem remote submission attempt.</summary>
public sealed class UmbfySubmissionResult
{
    public bool Succeeded { get; init; }

    public UmbfySubmissionMode Mode { get; init; }

    public string Message { get; init; } = string.Empty;

    public string? RemoteReference { get; init; }

    /// <summary>True when the remote rejected the request permanently (auth/validation 4xx except 408/429).</summary>
    public bool IsPermanentFailure { get; init; }

    public static UmbfySubmissionResult LocalOnly(string message = "Saved locally. Remote Ecosystem submission is not configured.") =>
        new()
        {
            Succeeded = true,
            Mode = UmbfySubmissionMode.LocalOnly,
            Message = message,
        };

    public static UmbfySubmissionResult RemoteSubmitted(string? remoteReference, string message = "Submitted to Ecosystem.") =>
        new()
        {
            Succeeded = true,
            Mode = UmbfySubmissionMode.RemoteSubmitted,
            Message = message,
            RemoteReference = remoteReference,
        };

    public static UmbfySubmissionResult RemoteUnavailable(string message) =>
        new()
        {
            Succeeded = false,
            Mode = UmbfySubmissionMode.RemoteUnavailable,
            Message = message,
            IsPermanentFailure = false,
        };

    public static UmbfySubmissionResult RemoteRejected(string message) =>
        new()
        {
            Succeeded = false,
            Mode = UmbfySubmissionMode.RemoteUnavailable,
            Message = message,
            IsPermanentFailure = true,
        };
}
