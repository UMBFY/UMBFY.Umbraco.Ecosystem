using UMBFY.Umbraco.PropertyRules.Diagnostics;
using UMBFY.Umbraco.PropertyRules.Domain.Rules;

namespace UMBFY.Umbraco.PropertyRules.Services;

/// <summary>
/// The package's application service: cached reads for the runtime, validated writes for
/// the Management API. Controllers never touch the repository directly, so caching,
/// validation and cache invalidation cannot be bypassed by adding an endpoint.
/// </summary>
public interface IPropertyRuleService
{
    /// <summary>
    /// Rules for one content type, from cache, with each reference's alias refreshed from
    /// the live schema so a renamed property still reads correctly. This is the hot path
    /// the content editor calls.
    /// </summary>
    Task<IReadOnlyList<PropertyRule>> GetForContentTypeAsync(
        Guid contentTypeKey,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Only the enabled rules for one content type, for the runtime and the publish
    /// validator. Returns an empty list when the package is disabled by configuration.
    /// </summary>
    Task<IReadOnlyList<PropertyRule>> GetActiveForContentTypeAsync(
        Guid contentTypeKey,
        CancellationToken cancellationToken = default);

    /// <summary>Every stored rule, for the central management view.</summary>
    Task<IReadOnlyList<PropertyRule>> GetAllAsync(CancellationToken cancellationToken = default);

    /// <summary>A single rule, or null.</summary>
    Task<PropertyRule?> GetAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>Validates and stores a new rule.</summary>
    Task<RuleOperationResult> CreateAsync(
        PropertyRule rule,
        string? actor,
        CancellationToken cancellationToken = default);

    /// <summary>Validates and stores an update, honouring the concurrency version.</summary>
    Task<RuleOperationResult> UpdateAsync(
        PropertyRule rule,
        int expectedVersion,
        string? actor,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Stores several rules as one transaction, for import: either all of them land or none
    /// does. Validation and limits are the caller's to check first — this is the commit
    /// step, not a second gate.
    /// </summary>
    /// <returns>True when every rule was stored; false when nothing was.</returns>
    Task<bool> ApplyBatchAsync(
        IReadOnlyList<Persistence.RuleBatchWrite> writes,
        string? actor = null,
        CancellationToken cancellationToken = default);

    /// <summary>Deletes a rule.</summary>
    Task<RuleOperationResult> DeleteAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>Copies a rule, disabled, with a distinct name, so the copy cannot surprise editors.</summary>
    Task<RuleOperationResult> DuplicateAsync(
        Guid id,
        string? actor,
        CancellationToken cancellationToken = default);

    /// <summary>Enables or disables a rule without touching its configuration.</summary>
    Task<RuleOperationResult> SetEnabledAsync(
        Guid id,
        bool enabled,
        string? actor,
        CancellationToken cancellationToken = default);

    /// <summary>Validates a rule without storing it, for the editor's live feedback.</summary>
    Task<IReadOnlyList<RuleDiagnostic>> ValidateAsync(
        PropertyRule rule,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Diagnostics for every stored rule, or for one content type when
    /// <paramref name="contentTypeKey"/> is given.
    /// </summary>
    Task<IReadOnlyList<RuleDiagnostic>> GetDiagnosticsAsync(
        Guid? contentTypeKey = null,
        CancellationToken cancellationToken = default);
}
