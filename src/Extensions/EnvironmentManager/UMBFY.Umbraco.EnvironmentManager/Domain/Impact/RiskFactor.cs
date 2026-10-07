using UMBFY.Umbraco.Shared;

namespace UMBFY.Umbraco.EnvironmentManager.Domain.Impact;

/// <summary>Explicit, explainable contribution to a finding's risk score.</summary>
public sealed class RiskFactor
{
    public RiskFactor(
        string code,
        int contribution,
        string message,
        string? evidence = null,
        bool blocksAutomaticPlanning = false)
    {
        Code = Ensure.NotEmpty(code, nameof(code));
        Contribution = Math.Clamp(contribution, 0, 100);
        Message = Ensure.NotEmpty(message, nameof(message));
        Evidence = evidence;
        BlocksAutomaticPlanning = blocksAutomaticPlanning;
    }

    public string Code { get; }
    public int Contribution { get; }
    public string Message { get; }
    public string? Evidence { get; }
    public bool BlocksAutomaticPlanning { get; }
}
