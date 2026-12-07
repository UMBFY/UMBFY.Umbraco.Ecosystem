using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using UMBFY.Umbraco.PropertyRules.Caching;
using UMBFY.Umbraco.PropertyRules.Configuration;
using UMBFY.Umbraco.PropertyRules.Diagnostics;
using UMBFY.Umbraco.PropertyRules.Domain.Conditions;
using UMBFY.Umbraco.PropertyRules.Domain.Rules;
using UMBFY.Umbraco.PropertyRules.Domain.Schema;
using UMBFY.Umbraco.PropertyRules.Internal;
using UMBFY.Umbraco.PropertyRules.Persistence;
using UMBFY.Umbraco.PropertyRules.Validation;

namespace UMBFY.Umbraco.PropertyRules.Services;

/// <summary>
/// Default <see cref="IPropertyRuleService"/>: cached reads, validated writes, and cache
/// invalidation on every write.
/// </summary>
public sealed class PropertyRuleService : IPropertyRuleService
{
    private readonly IPropertyRuleRepository _repository;
    private readonly IPropertyRuleCache _cache;
    private readonly IContentTypeSchemaProvider _schema;
    private readonly IOptionsMonitor<PropertyRulesOptions> _options;
    private readonly ILogger<PropertyRuleService> _logger;

    /// <summary>Creates the service.</summary>
    public PropertyRuleService(
        IPropertyRuleRepository repository,
        IPropertyRuleCache cache,
        IContentTypeSchemaProvider schema,
        IOptionsMonitor<PropertyRulesOptions> options,
        ILogger<PropertyRuleService> logger)
    {
        _repository = Guard.NotNull(repository);
        _cache = Guard.NotNull(cache);
        _schema = Guard.NotNull(schema);
        _options = Guard.NotNull(options);
        _logger = Guard.NotNull(logger);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<PropertyRule>> GetForContentTypeAsync(
        Guid contentTypeKey,
        CancellationToken cancellationToken = default)
    {
        if (contentTypeKey == Guid.Empty)
        {
            return Array.Empty<PropertyRule>();
        }

        return await _cache.GetOrAddAsync(
                contentTypeKey,
                async token =>
                {
                    IReadOnlyList<PropertyRule> stored = await _repository
                        .GetByContentTypeAsync(contentTypeKey, token)
                        .ConfigureAwait(false);

                    // Refresh aliases from the live schema while we hold it. Rules are
                    // matched by key, so a renamed property keeps working; without this the
                    // UI and diagnostics would keep showing the old alias.
                    ContentTypeSchema? schema = await _schema
                        .GetAsync(contentTypeKey, token)
                        .ConfigureAwait(false);

                    return schema is null
                        ? stored
                        : stored.Select(rule => RefreshAliases(rule, schema)).ToArray();
                },
                cancellationToken)
            .ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<PropertyRule>> GetActiveForContentTypeAsync(
        Guid contentTypeKey,
        CancellationToken cancellationToken = default)
    {
        if (!_options.CurrentValue.Enabled)
        {
            return Array.Empty<PropertyRule>();
        }

        IReadOnlyList<PropertyRule> rules = await GetForContentTypeAsync(contentTypeKey, cancellationToken)
            .ConfigureAwait(false);

        return rules.Where(rule => rule.Enabled).ToArray();
    }

    /// <inheritdoc />
    public Task<IReadOnlyList<PropertyRule>> GetAllAsync(CancellationToken cancellationToken = default) =>
        _repository.GetAllAsync(cancellationToken);

    /// <inheritdoc />
    public Task<PropertyRule?> GetAsync(Guid id, CancellationToken cancellationToken = default) =>
        _repository.GetByIdAsync(id, cancellationToken);

    /// <inheritdoc />
    public async Task<RuleOperationResult> CreateAsync(
        PropertyRule rule,
        string? actor,
        CancellationToken cancellationToken = default)
    {
        Guard.NotNull(rule);

        ContentTypeSchema? schema = await _schema
            .GetAsync(rule.ContentTypeKey, cancellationToken)
            .ConfigureAwait(false);

        if (schema is null)
        {
            return RuleOperationResult.Fail(RuleOperationStatus.ContentTypeNotFound);
        }

        int existing = await _repository
            .CountForContentTypeAsync(rule.ContentTypeKey, cancellationToken)
            .ConfigureAwait(false);

        if (existing >= _options.CurrentValue.MaxRulesPerContentType)
        {
            return RuleOperationResult.Fail(
                RuleOperationStatus.LimitExceeded,
                [
                    new RuleDiagnostic
                    {
                        Code = DiagnosticCodes.NoTargets,
                        Severity = DiagnosticSeverity.Error,
                        Message =
                            $"\"{schema.Alias}\" already has {existing} rules, which is the configured "
                            + $"maximum of {_options.CurrentValue.MaxRulesPerContentType}. Delete or "
                            + "consolidate a rule, or raise UMBFY:PropertyRules:MaxRulesPerContentType.",
                        ContentTypeKey = rule.ContentTypeKey,
                    },
                ]);
        }

        PropertyRule candidate = Normalize(rule, schema);
        IReadOnlyList<RuleDiagnostic> diagnostics = RuleValidator.Validate(candidate, schema);

        if (HasBlockingError(diagnostics))
        {
            return RuleOperationResult.Fail(RuleOperationStatus.Invalid, diagnostics);
        }

        PropertyRule stored = await _repository
            .CreateAsync(candidate, actor, cancellationToken)
            .ConfigureAwait(false);

        _cache.Invalidate(stored.ContentTypeKey);

        _logger.LogInformation(
            "Property Rules: created rule {RuleId} on content type {ContentTypeAlias}.",
            stored.Id,
            schema.Alias);

        return RuleOperationResult.Ok(stored, diagnostics);
    }

    /// <inheritdoc />
    public async Task<RuleOperationResult> UpdateAsync(
        PropertyRule rule,
        int expectedVersion,
        string? actor,
        CancellationToken cancellationToken = default)
    {
        Guard.NotNull(rule);

        PropertyRule? existing = await _repository
            .GetByIdAsync(rule.Id, cancellationToken)
            .ConfigureAwait(false);

        if (existing is null)
        {
            return RuleOperationResult.Fail(RuleOperationStatus.NotFound);
        }

        ContentTypeSchema? schema = await _schema
            .GetAsync(rule.ContentTypeKey, cancellationToken)
            .ConfigureAwait(false);

        if (schema is null)
        {
            return RuleOperationResult.Fail(RuleOperationStatus.ContentTypeNotFound);
        }

        PropertyRule candidate = Normalize(rule, schema);
        IReadOnlyList<RuleDiagnostic> diagnostics = RuleValidator.Validate(candidate, schema);

        if (HasBlockingError(diagnostics))
        {
            return RuleOperationResult.Fail(RuleOperationStatus.Invalid, diagnostics);
        }

        PropertyRule? stored = await _repository
            .UpdateAsync(candidate, expectedVersion, actor, cancellationToken)
            .ConfigureAwait(false);

        if (stored is null)
        {
            return RuleOperationResult.Fail(RuleOperationStatus.ConcurrencyConflict, diagnostics);
        }

        // Invalidate both: moving a rule between content types has to clear the one it left.
        _cache.Invalidate(stored.ContentTypeKey);
        if (existing.ContentTypeKey != stored.ContentTypeKey)
        {
            _cache.Invalidate(existing.ContentTypeKey);
        }

        return RuleOperationResult.Ok(stored, diagnostics);
    }

    /// <inheritdoc />
    public async Task<bool> ApplyBatchAsync(
        IReadOnlyList<Persistence.RuleBatchWrite> writes,
        string? actor = null,
        CancellationToken cancellationToken = default)
    {
        Guard.NotNull(writes);

        if (writes.Count == 0)
        {
            return true;
        }

        bool stored = await _repository
            .ApplyBatchAsync(writes, actor, cancellationToken)
            .ConfigureAwait(false);

        if (!stored)
        {
            _logger.LogWarning(
                "Property Rules: a batch of {Count} rules did not commit; nothing was written.",
                writes.Count);

            return false;
        }

        // Every content type the batch touched, including one a rule was moved away from.
        foreach (Guid contentTypeKey in writes
            .Select(write => write.Rule.ContentTypeKey)
            .Distinct())
        {
            _cache.Invalidate(contentTypeKey);
        }

        _logger.LogInformation("Property Rules: stored a batch of {Count} rules.", writes.Count);

        return true;
    }

    /// <inheritdoc />
    public async Task<RuleOperationResult> DeleteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        PropertyRule? existing = await _repository.GetByIdAsync(id, cancellationToken).ConfigureAwait(false);
        if (existing is null)
        {
            return RuleOperationResult.Fail(RuleOperationStatus.NotFound);
        }

        bool deleted = await _repository.DeleteAsync(id, cancellationToken).ConfigureAwait(false);
        if (!deleted)
        {
            return RuleOperationResult.Fail(RuleOperationStatus.NotFound);
        }

        _cache.Invalidate(existing.ContentTypeKey);

        _logger.LogInformation("Property Rules: deleted rule {RuleId}.", id);

        return RuleOperationResult.Ok(existing);
    }

    /// <inheritdoc />
    public async Task<RuleOperationResult> DuplicateAsync(
        Guid id,
        string? actor,
        CancellationToken cancellationToken = default)
    {
        PropertyRule? existing = await _repository.GetByIdAsync(id, cancellationToken).ConfigureAwait(false);
        if (existing is null)
        {
            return RuleOperationResult.Fail(RuleOperationStatus.NotFound);
        }

        IReadOnlyList<PropertyRule> siblings = await _repository
            .GetByContentTypeAsync(existing.ContentTypeKey, cancellationToken)
            .ConfigureAwait(false);

        var copy = new PropertyRule(
            Guid.NewGuid(),
            existing.ContentTypeKey,
            UniqueName(existing.Name, siblings),
            existing.Condition,
            existing.Targets)
        {
            SchemaVersion = existing.SchemaVersion,
            ContentTypeAlias = existing.ContentTypeAlias,
            Description = existing.Description,

            // A duplicate arrives disabled. Copying a rule is a step in authoring a
            // variant of it, and a second live rule on the same properties would change
            // what editors see the moment it is saved.
            Enabled = false,
            Priority = existing.Priority,
        };

        return await CreateAsync(copy, actor, cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<RuleOperationResult> SetEnabledAsync(
        Guid id,
        bool enabled,
        string? actor,
        CancellationToken cancellationToken = default)
    {
        PropertyRule? existing = await _repository.GetByIdAsync(id, cancellationToken).ConfigureAwait(false);
        if (existing is null)
        {
            return RuleOperationResult.Fail(RuleOperationStatus.NotFound);
        }

        if (existing.Enabled == enabled)
        {
            return RuleOperationResult.Ok(existing);
        }

        PropertyRule? stored = await _repository
            .UpdateAsync(existing with { Enabled = enabled }, existing.Version, actor, cancellationToken)
            .ConfigureAwait(false);

        if (stored is null)
        {
            return RuleOperationResult.Fail(RuleOperationStatus.ConcurrencyConflict);
        }

        _cache.Invalidate(stored.ContentTypeKey);
        return RuleOperationResult.Ok(stored);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<RuleDiagnostic>> ValidateAsync(
        PropertyRule rule,
        CancellationToken cancellationToken = default)
    {
        Guard.NotNull(rule);

        ContentTypeSchema? schema = await _schema
            .GetAsync(rule.ContentTypeKey, cancellationToken)
            .ConfigureAwait(false);

        return RuleValidator.Validate(schema is null ? rule : Normalize(rule, schema), schema);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<RuleDiagnostic>> GetDiagnosticsAsync(
        Guid? contentTypeKey = null,
        CancellationToken cancellationToken = default)
    {
        IReadOnlyList<PropertyRule> rules = contentTypeKey is { } key
            ? await _repository.GetByContentTypeAsync(key, cancellationToken).ConfigureAwait(false)
            : await _repository.GetAllAsync(cancellationToken).ConfigureAwait(false);

        var findings = new List<RuleDiagnostic>();

        // ValidateSet's cross-rule checks only mean something within one content type, so
        // group first rather than comparing rules that can never affect each other.
        foreach (IGrouping<Guid, PropertyRule> group in rules.GroupBy(rule => rule.ContentTypeKey))
        {
            cancellationToken.ThrowIfCancellationRequested();

            ContentTypeSchema? schema = await _schema
                .GetAsync(group.Key, cancellationToken)
                .ConfigureAwait(false);

            findings.AddRange(RuleValidator.ValidateSet(group.ToArray(), schema));
        }

        return findings
            .OrderByDescending(finding => finding.Severity)
            .ThenBy(finding => finding.RuleName ?? string.Empty, StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }

    /// <summary>
    /// A rule is rejected only for findings an administrator cannot see the effect of and
    /// that make the rule actively harmful. Everything else is stored with a warning, so a
    /// half-authored rule can be saved and finished later.
    /// </summary>
    private static bool HasBlockingError(IReadOnlyList<RuleDiagnostic> diagnostics) =>
        diagnostics.Any(finding =>
            finding.Severity == DiagnosticSeverity.Error
            && finding.Code is DiagnosticCodes.MissingContentType
                or DiagnosticCodes.DuplicateTarget
                or DiagnosticCodes.InvalidRegex
                or DiagnosticCodes.ConditionTooDeep);

    /// <summary>
    /// Brings a rule in line with the live schema before it is validated or stored: refresh
    /// aliases, trim to the configured ceilings and stamp the current schema version.
    /// </summary>
    private static PropertyRule Normalize(PropertyRule rule, ContentTypeSchema schema)
    {
        PropertyRule refreshed = RefreshAliases(rule, schema);

        RuleTarget[] targets = refreshed.Targets.Count <= PropertyRule.MaxTargets
            ? refreshed.Targets.ToArray()
            : refreshed.Targets.Take(PropertyRule.MaxTargets).ToArray();

        return refreshed with
        {
            ContentTypeAlias = schema.Alias,
            SchemaVersion = PropertyRulesConstants.RuleSchemaVersion,
            Targets = targets,
        };
    }

    /// <summary>
    /// Rewrites every property reference's alias from the live schema. References are
    /// matched by key, so this changes display only — but it is what keeps a renamed
    /// property from showing a stale alias everywhere in the UI.
    /// </summary>
    private static PropertyRule RefreshAliases(PropertyRule rule, ContentTypeSchema schema) =>
        rule with
        {
            ContentTypeAlias = schema.Alias,
            Condition = RefreshAliases(rule.Condition, schema),
            Targets = rule.Targets
                .Select(target => new RuleTarget(
                    Refresh(target.Property, schema),
                    target.OnMatch,
                    target.OnMismatch))
                .ToArray(),
        };

    private static RuleConditionGroup RefreshAliases(RuleConditionGroup group, ContentTypeSchema schema) =>
        new(
            group.Logic,
            group.Conditions
                .Select(condition => new RuleCondition(
                    Refresh(condition.Source, schema),
                    condition.Operator,
                    condition.Values))
                .ToArray(),
            group.Groups
                .Select(child => RefreshAliases(child, schema))
                .ToArray());

    private static PropertyReference Refresh(PropertyReference reference, ContentTypeSchema schema)
    {
        PropertyDefinition? property = schema.Find(reference.PropertyKey);
        return property is null || string.Equals(property.Alias, reference.Alias, StringComparison.Ordinal)
            ? reference
            : reference with { Alias = property.Alias };
    }

    /// <summary>
    /// Produces a name no sibling rule already uses, so a list of duplicates stays readable
    /// instead of showing three rules all called "Copy of X".
    /// </summary>
    private static string UniqueName(string original, IReadOnlyList<PropertyRule> siblings)
    {
        var taken = siblings
            .Select(rule => rule.Name)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        string candidate = $"{original} (copy)";
        if (!taken.Contains(candidate))
        {
            return Truncate(candidate);
        }

        for (int suffix = 2; suffix < 100; suffix++)
        {
            candidate = $"{original} (copy {suffix})";
            if (!taken.Contains(candidate))
            {
                return Truncate(candidate);
            }
        }

        return Truncate($"{original} (copy {Guid.NewGuid():N})");
    }

    private static string Truncate(string value) => value.Length <= 255 ? value : value[..255];
}
