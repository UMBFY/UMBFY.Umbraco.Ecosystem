using Umbraco.Cms.Core.Models;

namespace UMBFY.Umbraco.PropertyRules.Validation;

/// <summary>
/// Validates content against the conditional-required rules of its content type and of
/// every Element Type nested inside it.
/// <para>
/// An interface so the publish handler's failure policy can be tested against a validator
/// that faults, which is the path that decides whether a broken rule set blocks publishing
/// or lets it through.
/// </para>
/// </summary>
public interface IContentRuleValidator
{
    /// <summary>
    /// Validates one document for the cultures being published.
    /// </summary>
    /// <param name="content">The content being published.</param>
    /// <param name="cultures">
    /// Cultures being published. Pass an empty list for invariant content; a variant
    /// document is only validated for the cultures actually going live.
    /// </param>
    /// <param name="cancellationToken">Cancellation token.</param>
    Task<IReadOnlyList<PropertyRuleViolation>> ValidateAsync(
        IContent content,
        IReadOnlyList<string> cultures,
        CancellationToken cancellationToken = default);
}
