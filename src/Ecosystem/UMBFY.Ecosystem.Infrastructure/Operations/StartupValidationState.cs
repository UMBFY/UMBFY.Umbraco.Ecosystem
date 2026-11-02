namespace UMBFY.Ecosystem.Infrastructure.Operations;

public sealed class StartupValidationState
{
    public bool Completed { get; private set; }

    public bool IsValid { get; private set; } = true;

    public string Summary { get; private set; } = "not validated";

    public IReadOnlyList<string> FatalErrors { get; private set; } = [];

    public void MarkValidated(ProductionStartupReport report)
    {
        ArgumentNullException.ThrowIfNull(report);
        Completed = true;
        IsValid = report.FatalErrors.Count == 0;
        FatalErrors = report.FatalErrors.ToList();
        Summary = report.ToString();
    }

    public void MarkFailed(string reason)
    {
        Completed = true;
        IsValid = false;
        FatalErrors = [reason];
        Summary = reason;
    }
}
