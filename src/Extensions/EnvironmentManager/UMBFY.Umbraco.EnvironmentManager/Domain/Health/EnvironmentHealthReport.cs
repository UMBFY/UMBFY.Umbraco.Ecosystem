namespace UMBFY.Umbraco.EnvironmentManager.Domain.Health;

public sealed class EnvironmentHealthReport
{
    public EnvironmentHealthReport(
        HealthState overall,
        IEnumerable<HealthCheckResult> checks,
        DateTimeOffset checkedUtc)
    {
        Overall = overall;
        Checks = checks?.ToArray() ?? throw new ArgumentNullException(nameof(checks));
        CheckedUtc = checkedUtc;
    }

    public HealthState Overall { get; }

    public IReadOnlyList<HealthCheckResult> Checks { get; }

    public DateTimeOffset CheckedUtc { get; }
}
