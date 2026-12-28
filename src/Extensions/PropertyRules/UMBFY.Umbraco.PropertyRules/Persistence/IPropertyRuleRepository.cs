using UMBFY.Umbraco.PropertyRules.Domain.Rules;

namespace UMBFY.Umbraco.PropertyRules.Persistence;

/// <summary>
/// One write in a batch: a rule, and the version it is expected to replace.
/// </summary>
/// <param name="Rule">The rule to store.</param>
/// <param name="ExpectedVersion">
/// The stored version this write replaces, or null to insert a new rule.
/// </param>
public readonly record struct RuleBatchWrite(PropertyRule Rule, int? ExpectedVersion);

/// <summary>Stored-rule access. Implementations are expected to be transactional per call.</summary>
public interface IPropertyRuleRepository
{
    /// <summary>Every rule for one content type, in evaluation order.</summary>
    Task<IReadOnlyList<PropertyRule>> GetByContentTypeAsync(
        Guid contentTypeKey,
        CancellationToken cancellationToken = default);

    /// <summary>Every stored rule, in content type then evaluation order.</summary>
    Task<IReadOnlyList<PropertyRule>> GetAllAsync(CancellationToken cancellationToken = default);

    /// <summary>A single rule, or null.</summary>
    Task<PropertyRule?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>Content type keys that have at least one rule. Used to warm and scope caches.</summary>
    Task<IReadOnlyList<Guid>> GetContentTypeKeysWithRulesAsync(CancellationToken cancellationToken = default);

    /// <summary>Number of rules stored for one content type.</summary>
    Task<int> CountForContentTypeAsync(Guid contentTypeKey, CancellationToken cancellationToken = default);

    /// <summary>Inserts a new rule. Fails if the id already exists.</summary>
    Task<PropertyRule> CreateAsync(PropertyRule rule, string? actor, CancellationToken cancellationToken = default);

    /// <summary>
    /// Updates a rule, rejecting the write when <paramref name="expectedVersion"/> no longer
    /// matches the stored version.
    /// </summary>
    /// <returns>The stored rule, or null when the rule is gone or the version is stale.</returns>
    Task<PropertyRule?> UpdateAsync(
        PropertyRule rule,
        int expectedVersion,
        string? actor,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Applies several writes as one transaction: either every rule is stored or none is.
    /// <para>
    /// Import needs this. Applying rules one at a time left a half-imported rule set behind
    /// whenever an entry in the middle failed — a concurrent edit, a limit, a constraint —
    /// and an administrator had no way to tell which rules were new and which were already
    /// there. Nothing partial is worth having here: a rule set is a unit.
    /// </para>
    /// </summary>
    /// <returns>True when every write landed; false when none did.</returns>
    Task<bool> ApplyBatchAsync(
        IReadOnlyList<RuleBatchWrite> writes,
        string? actor,
        CancellationToken cancellationToken = default);

    /// <summary>Deletes a rule. Returns false when it was already gone.</summary>
    Task<bool> DeleteAsync(Guid id, CancellationToken cancellationToken = default);
}
