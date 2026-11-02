using UMBFY.Umbraco.Shared;

namespace UMBFY.Umbraco.EnvironmentManager.Domain.Planning;

public sealed class PlanBlocker
{
    public PlanBlocker(string code, string message, string? relatedItem = null, string? evidence = null)
    {
        Code = Ensure.NotEmpty(code, nameof(code));
        Message = Ensure.NotEmpty(message, nameof(message));
        RelatedItem = string.IsNullOrWhiteSpace(relatedItem) ? null : relatedItem.Trim();
        Evidence = string.IsNullOrWhiteSpace(evidence) ? null : evidence.Trim();
    }

    public string Code { get; }
    public string Message { get; }
    public string? RelatedItem { get; }
    public string? Evidence { get; }
}
