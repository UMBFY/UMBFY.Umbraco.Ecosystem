using UMBFY.Umbraco.PropertyRules.Domain.Rules;
using UMBFY.Umbraco.PropertyRules.Internal;
using Umbraco.Cms.Infrastructure.Scoping;

namespace UMBFY.Umbraco.PropertyRules.Persistence;

/// <summary>
/// NPoco-backed rule store in the host's own Umbraco database. No external store and no
/// separate connection string: the package uses the scope provider the CMS already owns,
/// so it inherits the host's transaction, retry and provider configuration.
/// </summary>
public sealed class NPocoPropertyRuleRepository : IPropertyRuleRepository
{
    private const string RulesTable = PropertyRulesConstants.RulesTableName;
    private const string TargetsTable = PropertyRulesConstants.RuleTargetsTableName;

    private readonly IScopeProvider _scopeProvider;

    /// <summary>Creates the repository.</summary>
    public NPocoPropertyRuleRepository(IScopeProvider scopeProvider) =>
        _scopeProvider = Guard.NotNull(scopeProvider);

    /// <inheritdoc />
    public Task<IReadOnlyList<PropertyRule>> GetByContentTypeAsync(
        Guid contentTypeKey,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        using IScope scope = _scopeProvider.CreateScope(autoComplete: true);
        List<PropertyRuleDto> rows = scope.Database.Fetch<PropertyRuleDto>(
            $"SELECT * FROM {RulesTable} WHERE contentTypeKey = @0 ORDER BY priority ASC, id ASC",
            contentTypeKey);

        IReadOnlyList<PropertyRule> rules = rows.Select(PropertyRuleDtoMapper.ToDomain).ToArray();
        return Task.FromResult(rules);
    }

    /// <inheritdoc />
    public Task<IReadOnlyList<PropertyRule>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        using IScope scope = _scopeProvider.CreateScope(autoComplete: true);
        List<PropertyRuleDto> rows = scope.Database.Fetch<PropertyRuleDto>(
            $"SELECT * FROM {RulesTable} ORDER BY contentTypeAlias ASC, priority ASC, id ASC");

        IReadOnlyList<PropertyRule> rules = rows.Select(PropertyRuleDtoMapper.ToDomain).ToArray();
        return Task.FromResult(rules);
    }

    /// <inheritdoc />
    public Task<PropertyRule?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        using IScope scope = _scopeProvider.CreateScope(autoComplete: true);
        PropertyRuleDto? row = scope.Database.SingleOrDefault<PropertyRuleDto>(
            $"SELECT * FROM {RulesTable} WHERE id = @0",
            id);

        return Task.FromResult(row is null ? null : PropertyRuleDtoMapper.ToDomain(row));
    }

    /// <inheritdoc />
    public Task<IReadOnlyList<Guid>> GetContentTypeKeysWithRulesAsync(
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        using IScope scope = _scopeProvider.CreateScope(autoComplete: true);
        List<Guid> keys = scope.Database.Fetch<Guid>(
            $"SELECT DISTINCT contentTypeKey FROM {RulesTable} WHERE enabled = @0",
            true);

        return Task.FromResult<IReadOnlyList<Guid>>(keys);
    }

    /// <inheritdoc />
    public Task<int> CountForContentTypeAsync(Guid contentTypeKey, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        using IScope scope = _scopeProvider.CreateScope(autoComplete: true);
        int count = scope.Database.ExecuteScalar<int>(
            $"SELECT COUNT(1) FROM {RulesTable} WHERE contentTypeKey = @0",
            contentTypeKey);

        return Task.FromResult(count);
    }

    /// <inheritdoc />
    public Task<PropertyRule> CreateAsync(
        PropertyRule rule,
        string? actor,
        CancellationToken cancellationToken = default)
    {
        Guard.NotNull(rule);
        cancellationToken.ThrowIfCancellationRequested();

        DateTimeOffset now = DateTimeOffset.UtcNow;
        PropertyRule stored = rule with
        {
            CreatedUtc = now,
            UpdatedUtc = now,
            Version = 1,
        };

        PropertyRuleDto dto = PropertyRuleDtoMapper.ToDto(stored);
        dto.CreatedBy = Trim(actor);
        dto.UpdatedBy = Trim(actor);

        // One scope for the header and its derived reference rows: a rule must never be
        // visible without the rows the "which rules target this property" query depends on.
        using IScope scope = _scopeProvider.CreateScope();
        scope.Database.Insert(dto);
        InsertReferenceRows(scope, stored);
        scope.Complete();

        return Task.FromResult(stored);
    }

    /// <inheritdoc />
    public Task<PropertyRule?> UpdateAsync(
        PropertyRule rule,
        int expectedVersion,
        string? actor,
        CancellationToken cancellationToken = default)
    {
        Guard.NotNull(rule);
        cancellationToken.ThrowIfCancellationRequested();

        using IScope scope = _scopeProvider.CreateScope();

        PropertyRuleDto? existing = scope.Database.SingleOrDefault<PropertyRuleDto>(
            $"SELECT * FROM {RulesTable} WHERE id = @0",
            rule.Id);

        if (existing is null || existing.Version != expectedVersion)
        {
            // Stale or missing: complete the (read-only) scope and report no write rather
            // than clobbering a concurrent edit.
            scope.Complete();
            return Task.FromResult<PropertyRule?>(null);
        }

        PropertyRule stored = rule with
        {
            CreatedUtc = new DateTimeOffset(DateTime.SpecifyKind(existing.CreatedUtc, DateTimeKind.Utc)),
            UpdatedUtc = DateTimeOffset.UtcNow,
            Version = existing.Version + 1,
        };

        PropertyRuleDto dto = PropertyRuleDtoMapper.ToDto(stored);
        dto.CreatedBy = existing.CreatedBy;
        dto.UpdatedBy = Trim(actor);

        int affected = scope.Database.Execute(
            $"""
            UPDATE {RulesTable}
            SET contentTypeKey = @0, contentTypeAlias = @1, name = @2, description = @3,
                enabled = @4, priority = @5, schemaVersion = @6, specification = @7,
                updatedUtc = @8, updatedBy = @9, version = @10
            WHERE id = @11 AND version = @12
            """,
            // Explicit object[] so the nullable description and actor can be passed as
            // SQL NULL without the params array becoming object?[].
            [
                dto.ContentTypeKey,
                dto.ContentTypeAlias,
                dto.Name,
                (object?)dto.Description ?? DBNull.Value,
                dto.Enabled,
                dto.Priority,
                dto.SchemaVersion,
                dto.Specification,
                dto.UpdatedUtc,
                (object?)dto.UpdatedBy ?? DBNull.Value,
                dto.Version,
                dto.Id,
                expectedVersion,
            ]);

        if (affected == 0)
        {
            // Lost a race between the read and the write. Same answer as a stale version.
            scope.Complete();
            return Task.FromResult<PropertyRule?>(null);
        }

        scope.Database.Execute($"DELETE FROM {TargetsTable} WHERE ruleId = @0", rule.Id);
        InsertReferenceRows(scope, stored);
        scope.Complete();

        return Task.FromResult<PropertyRule?>(stored);
    }

    /// <inheritdoc />
    public async Task<bool> ApplyBatchAsync(
        IReadOnlyList<RuleBatchWrite> writes,
        string? actor,
        CancellationToken cancellationToken = default)
    {
        Guard.NotNull(writes);

        if (writes.Count == 0)
        {
            return true;
        }

        // Umbraco's scopes nest: the inner scopes each CreateAsync and UpdateAsync open join
        // this one, and their Complete() is only a vote. The outermost scope decides, so
        // returning without completing this one rolls the whole batch back — including the
        // reference rows the inner calls inserted. An exception does the same.
        using IScope scope = _scopeProvider.CreateScope();

        foreach (RuleBatchWrite write in writes)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (write.ExpectedVersion is { } expectedVersion)
            {
                PropertyRule? updated = await UpdateAsync(write.Rule, expectedVersion, actor, cancellationToken)
                    .ConfigureAwait(false);

                if (updated is null)
                {
                    return false;
                }
            }
            else
            {
                await CreateAsync(write.Rule, actor, cancellationToken).ConfigureAwait(false);
            }
        }

        scope.Complete();
        return true;
    }

    /// <inheritdoc />
    public Task<bool> DeleteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        using IScope scope = _scopeProvider.CreateScope();
        scope.Database.Execute($"DELETE FROM {TargetsTable} WHERE ruleId = @0", id);
        int affected = scope.Database.Execute($"DELETE FROM {RulesTable} WHERE id = @0", id);
        scope.Complete();

        return Task.FromResult(affected > 0);
    }

    private static void InsertReferenceRows(IScope scope, PropertyRule rule)
    {
        foreach (PropertyRuleTargetDto row in PropertyRuleDtoMapper.ToReferenceRows(rule))
        {
            scope.Database.Insert(row);
        }
    }

    private static string? Trim(string? value) =>
        string.IsNullOrWhiteSpace(value)
            ? null
            : (value.Length <= 255 ? value.Trim() : value.Trim()[..255]);
}
