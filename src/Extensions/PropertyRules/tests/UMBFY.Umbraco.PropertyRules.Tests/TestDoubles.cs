using Microsoft.Extensions.Options;

using UMBFY.Umbraco.PropertyRules.Diagnostics;
using UMBFY.Umbraco.PropertyRules.Domain.Rules;
using UMBFY.Umbraco.PropertyRules.Domain.Schema;
using UMBFY.Umbraco.PropertyRules.Services;

namespace UMBFY.Umbraco.PropertyRules.Tests;

/// <summary>A schema provider over a fixed set of content types.</summary>
internal sealed class StubSchemaProvider : IContentTypeSchemaProvider
{
    private readonly Dictionary<Guid, ContentTypeSchema> _byKey;

    internal StubSchemaProvider(params ContentTypeSchema[] schemas) =>
        _byKey = schemas.ToDictionary(schema => schema.Key);

    /// <summary>Set to make <see cref="GetAsync"/> throw, for failure-path tests.</summary>
    internal Exception? Fault { get; set; }

    /// <inheritdoc />
    public Task<ContentTypeSchema?> GetAsync(Guid contentTypeKey, CancellationToken cancellationToken = default)
    {
        if (Fault is not null)
        {
            throw Fault;
        }

        return Task.FromResult(_byKey.TryGetValue(contentTypeKey, out ContentTypeSchema? schema) ? schema : null);
    }

    /// <inheritdoc />
    public Task<IReadOnlyList<ContentTypeSchema>> GetAllAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<ContentTypeSchema>>(_byKey.Values.ToArray());
}

/// <summary>A rule service over a fixed set of rules, with no persistence.</summary>
internal sealed class StubRuleService : IPropertyRuleService
{
    private readonly Dictionary<Guid, List<PropertyRule>> _byContentType = new();

    internal StubRuleService(params PropertyRule[] rules)
    {
        foreach (PropertyRule rule in rules)
        {
            Add(rule);
        }
    }

    /// <summary>Rules handed to <see cref="ApplyBatchAsync"/>, in order.</summary>
    internal List<Persistence.RuleBatchWrite> BatchWrites { get; } = [];

    /// <summary>How many times <see cref="ApplyBatchAsync"/> was called.</summary>
    internal int BatchCalls { get; private set; }

    /// <summary>Set to make the batch report that it did not commit, as a rollback would.</summary>
    internal bool FailBatch { get; set; }

    /// <summary>Set to make the batch throw, as a constraint violation would.</summary>
    internal Exception? BatchFault { get; set; }

    /// <summary>Error-severity findings <see cref="ValidateAsync"/> returns, by rule id.</summary>
    internal Dictionary<Guid, IReadOnlyList<RuleDiagnostic>> Findings { get; } = new();

    /// <inheritdoc />
    public Task<bool> ApplyBatchAsync(
        IReadOnlyList<Persistence.RuleBatchWrite> writes,
        string? actor = null,
        CancellationToken cancellationToken = default)
    {
        BatchCalls++;

        if (BatchFault is not null)
        {
            throw BatchFault;
        }

        if (FailBatch)
        {
            // A rollback leaves the store exactly as it was, so nothing is recorded.
            return Task.FromResult(false);
        }

        BatchWrites.AddRange(writes);

        foreach (Persistence.RuleBatchWrite write in writes)
        {
            Add(write.Rule);
        }

        return Task.FromResult(true);
    }

    internal void Add(PropertyRule rule)
    {
        if (!_byContentType.TryGetValue(rule.ContentTypeKey, out List<PropertyRule>? list))
        {
            list = [];
            _byContentType[rule.ContentTypeKey] = list;
        }

        list.Add(rule);
    }

    /// <inheritdoc />
    public Task<IReadOnlyList<PropertyRule>> GetForContentTypeAsync(
        Guid contentTypeKey,
        CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<PropertyRule>>(
            _byContentType.TryGetValue(contentTypeKey, out List<PropertyRule>? rules)
                ? rules.ToArray()
                : Array.Empty<PropertyRule>());

    /// <inheritdoc />
    public Task<IReadOnlyList<PropertyRule>> GetActiveForContentTypeAsync(
        Guid contentTypeKey,
        CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<PropertyRule>>(
            _byContentType.TryGetValue(contentTypeKey, out List<PropertyRule>? rules)
                ? rules.Where(rule => rule.Enabled).ToArray()
                : Array.Empty<PropertyRule>());

    /// <inheritdoc />
    public Task<IReadOnlyList<PropertyRule>> GetAllAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<PropertyRule>>(
            _byContentType.Values.SelectMany(rules => rules).ToArray());

    /// <inheritdoc />
    public Task<PropertyRule?> GetAsync(Guid id, CancellationToken cancellationToken = default) =>
        Task.FromResult(_byContentType.Values.SelectMany(rules => rules).FirstOrDefault(rule => rule.Id == id));

    /// <inheritdoc />
    public Task<RuleOperationResult> CreateAsync(
        PropertyRule rule,
        string? actor = null,
        CancellationToken cancellationToken = default)
    {
        Add(rule);
        return Task.FromResult(RuleOperationResult.Ok(rule));
    }

    /// <inheritdoc />
    public Task<RuleOperationResult> UpdateAsync(
        PropertyRule rule,
        int expectedVersion,
        string? actor = null,
        CancellationToken cancellationToken = default)
    {
        Add(rule);
        return Task.FromResult(RuleOperationResult.Ok(rule));
    }

    /// <inheritdoc />
    public Task<RuleOperationResult> DeleteAsync(Guid id, CancellationToken cancellationToken = default) =>
        Task.FromResult(RuleOperationResult.Fail(RuleOperationStatus.NotFound));

    /// <inheritdoc />
    public Task<RuleOperationResult> DuplicateAsync(
        Guid id,
        string? actor = null,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(RuleOperationResult.Fail(RuleOperationStatus.NotFound));

    /// <inheritdoc />
    public Task<RuleOperationResult> SetEnabledAsync(
        Guid id,
        bool enabled,
        string? actor = null,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(RuleOperationResult.Fail(RuleOperationStatus.NotFound));

    /// <inheritdoc />
    public Task<IReadOnlyList<RuleDiagnostic>> ValidateAsync(
        PropertyRule rule,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(
            Findings.TryGetValue(rule.Id, out IReadOnlyList<RuleDiagnostic>? findings)
                ? findings
                : Array.Empty<RuleDiagnostic>());

    /// <inheritdoc />
    public Task<IReadOnlyList<RuleDiagnostic>> GetDiagnosticsAsync(
        Guid? contentTypeKey = null,
        CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<RuleDiagnostic>>(Array.Empty<RuleDiagnostic>());
}

/// <summary>An options monitor over one fixed value.</summary>
internal sealed class StubOptions<T>(T value) : IOptionsMonitor<T>
    where T : class
{
    /// <inheritdoc />
    public T CurrentValue { get; set; } = value;

    /// <inheritdoc />
    public T Get(string? name) => CurrentValue;

    /// <inheritdoc />
    public IDisposable OnChange(Action<T, string?> listener) => new NoopDisposable();

    private sealed class NoopDisposable : IDisposable
    {
        public void Dispose()
        {
        }
    }
}
