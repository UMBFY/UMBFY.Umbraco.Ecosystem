namespace UMBFY.Umbraco.EnvironmentManager.Domain.Execution;

public sealed class ExecutionValidationResult
{
    public ExecutionValidationResult(
        bool passed,
        DeploymentFailureCode failureCode,
        IEnumerable<string> reasons)
    {
        Passed = passed;
        FailureCode = failureCode;
        Reasons = (reasons ?? Array.Empty<string>())
            .Where(r => !string.IsNullOrWhiteSpace(r))
            .Select(r => r.Trim())
            .Distinct(StringComparer.Ordinal)
            .OrderBy(r => r, StringComparer.Ordinal)
            .ToArray();
    }

    public bool Passed { get; }
    public DeploymentFailureCode FailureCode { get; }
    public IReadOnlyList<string> Reasons { get; }

    public static ExecutionValidationResult Ok() =>
        new(true, DeploymentFailureCode.None, Array.Empty<string>());

    public static ExecutionValidationResult Fail(DeploymentFailureCode code, params string[] reasons) =>
        new(false, code, reasons);
}
