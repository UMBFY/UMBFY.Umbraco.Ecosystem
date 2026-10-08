using UMBFY.Umbraco.Shared;

namespace UMBFY.Umbraco.EnvironmentManager.Domain.Planning;

/// <summary>Explicit precondition or postcondition for a promotion step.</summary>
public sealed class StepCondition
{
    public StepCondition(string code, string message, string? evidence = null)
    {
        Code = Ensure.NotEmpty(code, nameof(code));
        Message = Ensure.NotEmpty(message, nameof(message));
        Evidence = string.IsNullOrWhiteSpace(evidence) ? null : evidence.Trim();
    }

    public string Code { get; }
    public string Message { get; }
    public string? Evidence { get; }
}
