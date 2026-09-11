namespace UMBFY.Umbraco.Shared.Ecosystem;

/// <summary>How a Hub submission was handled (local vs optional remote).</summary>
public enum UmbfySubmissionMode
{
    LocalOnly = 0,
    RemoteConfigured = 1,
    RemoteUnavailable = 2,
    RemoteSubmitted = 3,
}
