namespace UMBFY.Umbraco.Shared.Feedback;

/// <summary>
/// Local submission lifecycle. Remote Ecosystem sync is optional and off by default;
/// <see cref="SubmittedLocally"/> is the truthful default after durable local persist.
/// </summary>
public enum UmbfyFeedbackStatus
{
    Draft = 0,
    SubmittedLocally = 1,
    Queued = 2,
    Sent = 3,
    Failed = 4,
    Resolved = 5,
}
