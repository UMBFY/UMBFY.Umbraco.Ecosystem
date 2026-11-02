using UMBFY.Umbraco.EnvironmentManager.Domain.Impact;
using UMBFY.Umbraco.Shared;

namespace UMBFY.Umbraco.EnvironmentManager.Domain.Planning;

public sealed class PlanWarning
{
    public PlanWarning(
        string code,
        string message,
        ImpactRiskLevel riskLevel,
        string? relatedItem = null,
        Guid? impactFindingId = null,
        string? evidence = null)
    {
        Code = Ensure.NotEmpty(code, nameof(code));
        Message = Ensure.NotEmpty(message, nameof(message));
        RiskLevel = riskLevel;
        RelatedItem = string.IsNullOrWhiteSpace(relatedItem) ? null : relatedItem.Trim();
        ImpactFindingId = impactFindingId;
        Evidence = string.IsNullOrWhiteSpace(evidence) ? null : evidence.Trim();
    }

    public string Code { get; }
    public string Message { get; }
    public ImpactRiskLevel RiskLevel { get; }
    public string? RelatedItem { get; }
    public Guid? ImpactFindingId { get; }
    public string? Evidence { get; }
}
