using Microsoft.Extensions.Logging;
using UMBFY.Umbraco.PropertyRules.Api.Models;
using UMBFY.Umbraco.PropertyRules.Diagnostics;
using UMBFY.Umbraco.PropertyRules.Domain.Rules;
using UMBFY.Umbraco.PropertyRules.Domain.Schema;
using UMBFY.Umbraco.PropertyRules.Internal;
using UMBFY.Umbraco.PropertyRules.Serialization;

namespace UMBFY.Umbraco.PropertyRules.Services;

/// <summary>
/// Default <see cref="IRuleTransferService"/>.
/// <para>
/// Import resolves content types by key first and by alias only when explicitly allowed,
/// because alias matching can silently attach rules to the wrong type after a rename. A
/// rule whose content type cannot be resolved is skipped with a reason rather than
/// guessed at.
/// </para>
/// </summary>
public sealed class RuleTransferService : IRuleTransferService
{
    private readonly IPropertyRuleService _rules;
    private readonly IContentTypeSchemaProvider _schema;
    private readonly ILogger<RuleTransferService> _logger;

    /// <summary>Creates the service.</summary>
    public RuleTransferService(
        IPropertyRuleService rules,
        IContentTypeSchemaProvider schema,
        ILogger<RuleTransferService> logger)
    {
        _rules = Guard.NotNull(rules);
        _schema = Guard.NotNull(schema);
        _logger = Guard.NotNull(logger);
    }

    /// <inheritdoc />
    public async Task<RuleExportModel> ExportAsync(
        Guid? contentTypeKey = null,
        Guid? ruleId = null,
        CancellationToken cancellationToken = default)
    {
        IReadOnlyList<PropertyRule> rules;

        if (ruleId is { } id)
        {
            PropertyRule? single = await _rules.GetAsync(id, cancellationToken).ConfigureAwait(false);
            rules = single is null ? Array.Empty<PropertyRule>() : new[] { single };
        }
        else if (contentTypeKey is { } key)
        {
            rules = await _rules.GetForContentTypeAsync(key, cancellationToken).ConfigureAwait(false);
        }
        else
        {
            rules = await _rules.GetAllAsync(cancellationToken).ConfigureAwait(false);
        }

        return new RuleExportModel
        {
            FormatVersion = 1,
            ExportedUtc = DateTimeOffset.UtcNow,
            Rules = rules.Select(rule => new ExportedRuleModel
            {
                // The id travels with the rule so re-importing the same export updates
                // rather than duplicating.
                Id = rule.Id,
                ContentTypeKey = rule.ContentTypeKey,
                ContentTypeAlias = rule.ContentTypeAlias,
                Name = rule.Name,
                Description = rule.Description,
                Enabled = rule.Enabled,
                Priority = rule.Priority,
                Specification = RuleSpecificationMapper.ToDocument(rule),
            }).ToArray(),
        };
    }

    /// <inheritdoc />
    public async Task<RuleImportResultModel> ImportAsync(
        RuleImportRequestModel request,
        string? actor,
        CancellationToken cancellationToken = default)
    {
        Guard.NotNull(request);

        var created = new List<RuleImportEntryModel>();
        var updated = new List<RuleImportEntryModel>();
        var skipped = new List<RuleImportEntryModel>();
        var diagnostics = new List<RuleDiagnosticModel>();

        // Resolve aliases once. Doing it per rule would re-read every content type in the
        // installation for every rule in the payload.
        Dictionary<string, ContentTypeSchema>? byAlias = null;
        if (request.AllowAliasFallback)
        {
            IReadOnlyList<ContentTypeSchema> all = await _schema
                .GetAllAsync(cancellationToken)
                .ConfigureAwait(false);

            byAlias = all
                .GroupBy(schema => schema.Alias, StringComparer.OrdinalIgnoreCase)
                .ToDictionary(group => group.Key, group => group.First(), StringComparer.OrdinalIgnoreCase);
        }

        foreach (ExportedRuleModel entry in request.Payload.Rules)
        {
            cancellationToken.ThrowIfCancellationRequested();

            RuleImportEntryModel descriptor = new()
            {
                Id = entry.Id,
                Name = entry.Name,
                ContentTypeAlias = entry.ContentTypeAlias,
            };

            ContentTypeSchema? schema = await ResolveAsync(entry, byAlias, cancellationToken)
                .ConfigureAwait(false);

            if (schema is null)
            {
                skipped.Add(WithReason(
                    descriptor,
                    request.AllowAliasFallback
                        ? $"No content type with key {entry.ContentTypeKey} or alias \"{entry.ContentTypeAlias}\" exists here."
                        : $"No content type with key {entry.ContentTypeKey} exists here. "
                          + "Enable alias fallback to match by alias instead."));
                continue;
            }

            PropertyRule? existing = entry.Id == Guid.Empty
                ? null
                : await _rules.GetAsync(entry.Id, cancellationToken).ConfigureAwait(false);

            if (existing is not null && !request.Overwrite)
            {
                skipped.Add(WithReason(
                    descriptor,
                    $"A rule with this id already exists (\"{existing.Name}\"). "
                        + "Enable overwrite to replace it."));
                continue;
            }

            PropertyRule candidate = Build(entry, schema, existing);

            IReadOnlyList<RuleDiagnostic> findings = await _rules
                .ValidateAsync(candidate, cancellationToken)
                .ConfigureAwait(false);

            diagnostics.AddRange(findings.Select(PropertyRuleMapperBridge.Map));

            if (request.DryRun)
            {
                // Report the intent without writing. The UI shows this before committing,
                // which is the whole point of defaulting to a dry run.
                (existing is null ? created : updated).Add(descriptor);
                continue;
            }

            RuleOperationResult result = existing is null
                ? await _rules.CreateAsync(candidate, actor, cancellationToken).ConfigureAwait(false)
                : await _rules
                    .UpdateAsync(candidate, existing.Version, actor, cancellationToken)
                    .ConfigureAwait(false);

            if (result.Succeeded)
            {
                (existing is null ? created : updated).Add(descriptor);
            }
            else
            {
                skipped.Add(WithReason(
                    descriptor,
                    result.Status switch
                    {
                        RuleOperationStatus.Invalid => "The rule is not valid on this environment.",
                        RuleOperationStatus.ConcurrencyConflict =>
                            "The rule changed while the import was running. Re-run the import.",
                        RuleOperationStatus.LimitExceeded =>
                            "The content type already has the maximum number of rules.",
                        _ => "The rule could not be stored.",
                    }));
            }
        }

        if (!request.DryRun)
        {
            _logger.LogInformation(
                "Property Rules import: {Created} created, {Updated} updated, {Skipped} skipped.",
                created.Count,
                updated.Count,
                skipped.Count);
        }

        return new RuleImportResultModel
        {
            DryRun = request.DryRun,
            Created = created,
            Updated = updated,
            Skipped = skipped,
            Diagnostics = diagnostics,
        };
    }

    /// <summary>
    /// Copies a descriptor with a skip reason. The API models are plain classes rather than
    /// records so the generated OpenAPI schema stays conventional, so this stands in for a
    /// <c>with</c> expression.
    /// </summary>
    private static RuleImportEntryModel WithReason(RuleImportEntryModel descriptor, string reason) => new()
    {
        Id = descriptor.Id,
        Name = descriptor.Name,
        ContentTypeAlias = descriptor.ContentTypeAlias,
        Reason = reason,
    };

    private async Task<ContentTypeSchema?> ResolveAsync(
        ExportedRuleModel entry,
        Dictionary<string, ContentTypeSchema>? byAlias,
        CancellationToken cancellationToken)
    {
        if (entry.ContentTypeKey != Guid.Empty)
        {
            ContentTypeSchema? byKey = await _schema
                .GetAsync(entry.ContentTypeKey, cancellationToken)
                .ConfigureAwait(false);

            if (byKey is not null)
            {
                return byKey;
            }
        }

        if (byAlias is null
            || string.IsNullOrWhiteSpace(entry.ContentTypeAlias)
            || !byAlias.TryGetValue(entry.ContentTypeAlias, out ContentTypeSchema? candidate))
        {
            return null;
        }

        // GetAllAsync returns schemas without properties, so re-read the matched type to get
        // them: validation and alias refresh both need the property list.
        return await _schema.GetAsync(candidate.Key, cancellationToken).ConfigureAwait(false);
    }

    private static PropertyRule Build(
        ExportedRuleModel entry,
        ContentTypeSchema schema,
        PropertyRule? existing)
    {
        RuleSpecificationDocument specification = entry.Specification ?? new RuleSpecificationDocument();

        RuleTarget[] targets = specification.Targets
            .Select(RuleSpecificationMapper.ToDomain)
            .Where(target => target is not null)
            .Select(target => target!)
            .ToArray();

        return new PropertyRule(
            entry.Id == Guid.Empty ? Guid.NewGuid() : entry.Id,
            schema.Key,
            string.IsNullOrWhiteSpace(entry.Name) ? "Imported rule" : entry.Name,
            RuleSpecificationMapper.ToDomain(specification.Condition),
            targets)
        {
            ContentTypeAlias = schema.Alias,
            Description = entry.Description,
            Enabled = entry.Enabled,
            Priority = entry.Priority,
            Version = existing?.Version ?? 0,
        };
    }
}

/// <summary>
/// Bridges to the API mapper without this service taking a dependency on the Api namespace's
/// controller types.
/// </summary>
internal static class PropertyRuleMapperBridge
{
    internal static RuleDiagnosticModel Map(RuleDiagnostic diagnostic) =>
        Api.PropertyRuleMapper.Map(diagnostic);
}
