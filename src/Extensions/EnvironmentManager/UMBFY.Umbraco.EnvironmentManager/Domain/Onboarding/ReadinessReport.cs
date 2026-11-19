namespace UMBFY.Umbraco.EnvironmentManager.Domain.Onboarding;

/// <summary>Outcome of a single readiness check.</summary>
public enum ReadinessStatus
{
    /// <summary>Check could not run (prerequisite missing).</summary>
    Skipped = 0,

    Pass = 1,

    /// <summary>Works, but should be improved before go-live.</summary>
    Warn = 2,

    /// <summary>Broken or unsafe; blocks the related workflow.</summary>
    Fail = 3,
}

/// <summary>
/// One readiness check with the fix next to the finding. This is the package's answer to
/// "did I configure this correctly?" — never just a red dot.
/// </summary>
/// <param name="Id">Stable machine id, e.g. <c>identity.configured</c>.</param>
/// <param name="Category">Grouping for the UI: <c>Identity</c>, <c>Security</c>, <c>Connectivity</c>, <c>Operations</c>, <c>Licensing</c>.</param>
/// <param name="Title">Short human title.</param>
/// <param name="Status">Check outcome.</param>
/// <param name="Detail">What was actually observed.</param>
/// <param name="FixHint">Concrete next action, written for an implementor.</param>
/// <param name="FixPath">Optional in-app path that resolves it, e.g. <c>view/settings</c>.</param>
/// <param name="DocsPath">Optional docs page, relative to the package docs root.</param>
/// <param name="IsBlocking">True when promotion cannot safely proceed until resolved.</param>
public sealed record ReadinessCheck(
    string Id,
    string Category,
    string Title,
    ReadinessStatus Status,
    string Detail,
    string? FixHint = null,
    string? FixPath = null,
    string? DocsPath = null,
    bool IsBlocking = false);

/// <summary>Aggregated readiness snapshot for this installation.</summary>
public sealed class ReadinessReport
{
    public ReadinessReport(IReadOnlyList<ReadinessCheck> checks, DateTimeOffset generatedUtc)
    {
        Checks = checks ?? Array.Empty<ReadinessCheck>();
        GeneratedUtc = generatedUtc;
    }

    public IReadOnlyList<ReadinessCheck> Checks { get; }

    public DateTimeOffset GeneratedUtc { get; }

    public int PassCount => Checks.Count(c => c.Status == ReadinessStatus.Pass);

    public int WarnCount => Checks.Count(c => c.Status == ReadinessStatus.Warn);

    public int FailCount => Checks.Count(c => c.Status == ReadinessStatus.Fail);

    /// <summary>True when nothing blocks the compare → plan → promote pipeline.</summary>
    public bool IsReady => !Checks.Any(c => c.IsBlocking && c.Status == ReadinessStatus.Fail);

    public ReadinessStatus WorstStatus => Checks.Count == 0
        ? ReadinessStatus.Skipped
        : Checks.Max(c => c.Status);

    /// <summary>Single-sentence summary for the dashboard banner.</summary>
    public string Headline => FailCount > 0
        ? $"{FailCount} issue{(FailCount == 1 ? string.Empty : "s")} to fix before promoting schema."
        : WarnCount > 0
            ? $"Ready, with {WarnCount} recommendation{(WarnCount == 1 ? string.Empty : "s")}."
            : "Environment Manager is configured and ready.";
}
