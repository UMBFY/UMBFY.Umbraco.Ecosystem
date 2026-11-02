using UMBFY.Umbraco.Shared;

namespace UMBFY.Umbraco.EnvironmentManager.Domain.Health;

public sealed class HealthCheckResult
{
    public HealthCheckResult(string key, HealthState state, string description)
    {
        Key = Ensure.NotEmpty(key, nameof(key));
        State = state;
        Description = Ensure.NotEmpty(description, nameof(description));
    }

    public string Key { get; }

    public HealthState State { get; }

    public string Description { get; }
}
