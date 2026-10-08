namespace UMBFY.Umbraco.EnvironmentManager.Domain.Verification;

public sealed class VerificationSummary
{
    public VerificationSummary(
        int totalPlannedSteps,
        int matched,
        int mismatched,
        int notExecuted,
        int unverifiable,
        int unexpectedAdded,
        int unexpectedModified,
        int unexpectedRemoved,
        int dependencyIssues,
        int driftFindings,
        int warnings,
        int errors)
    {
        TotalPlannedSteps = Math.Max(0, totalPlannedSteps);
        Matched = Math.Max(0, matched);
        Mismatched = Math.Max(0, mismatched);
        NotExecuted = Math.Max(0, notExecuted);
        Unverifiable = Math.Max(0, unverifiable);
        UnexpectedAdded = Math.Max(0, unexpectedAdded);
        UnexpectedModified = Math.Max(0, unexpectedModified);
        UnexpectedRemoved = Math.Max(0, unexpectedRemoved);
        DependencyIssues = Math.Max(0, dependencyIssues);
        DriftFindings = Math.Max(0, driftFindings);
        Warnings = Math.Max(0, warnings);
        Errors = Math.Max(0, errors);
    }

    public int TotalPlannedSteps { get; }
    public int Matched { get; }
    public int Mismatched { get; }
    public int NotExecuted { get; }
    public int Unverifiable { get; }
    public int UnexpectedAdded { get; }
    public int UnexpectedModified { get; }
    public int UnexpectedRemoved { get; }
    public int DependencyIssues { get; }
    public int DriftFindings { get; }
    public int Warnings { get; }
    public int Errors { get; }
}
