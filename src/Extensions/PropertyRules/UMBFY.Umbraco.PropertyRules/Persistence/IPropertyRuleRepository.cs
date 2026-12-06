using UMBFY.Umbraco.PropertyRules.Domain.Rules;

namespace UMBFY.Umbraco.PropertyRules.Persistence;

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

    /// <summary>Deletes a rule. Returns false when it was already gone.</summary>
    Task<bool> DeleteAsync(Guid id, CancellationToken cancellationToken = default);
}
