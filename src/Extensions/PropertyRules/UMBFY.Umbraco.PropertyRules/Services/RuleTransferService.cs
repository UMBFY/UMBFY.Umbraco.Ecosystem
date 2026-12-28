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

        // Two phases, and the split is the point. The whole payload is planned first —
        // content types resolved, property references remapped, duplicates and cross-rule
        // conflicts found — and only then is anything written, in one transaction. Applying
        // rules as they were read left a half-imported rule set behind whenever an entry in
        // the middle failed, and a dry run that reported "created" for a rule that would in
        // fact be rejected was worse than no dry run at all.
        ImportPlan plan = await PlanAsync(request, cancellationToken).ConfigureAwait(false);

        if (request.DryRun)
        {
            return plan.ToResult(dryRun: true, rolledBack: false);
        }

        if (plan.Invalid.Count > 0 && request.Atomic)
        {
            _logger.LogWarning(
                "Property Rules import abandoned: {Invalid} of {Total} rules are not valid here and the "
                + "import is atomic, so nothing was written.",
                plan.Invalid.Count,
                plan.Invalid.Count + plan.Writes.Count + plan.Skipped.Count);

            return plan.Rejected();
        }

        if (plan.Writes.Count == 0)
        {
            return plan.ToResult(dryRun: false, rolledBack: false);
        }

        bool committed;

        try
        {
            committed = await _rules
                .ApplyBatchAsync(
                    plan.Writes.Select(write => write.Write).ToArray(),
                    actor,
                    cancellationToken)
                .ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // The transaction rolled back, so the store is as it was. Reporting the failure
            // as a rolled-back import is the honest answer; claiming partial success is not.
            _logger.LogError(ex, "Property Rules import failed and rolled back; nothing was written.");
            committed = false;
        }

        if (!committed)
        {
            return plan.RolledBack();
        }

        _logger.LogInformation(
            "Property Rules import: {Created} created, {Updated} updated, {Invalid} invalid, {Skipped} skipped.",
            plan.Writes.Count(write => write.IsCreate),
            plan.Writes.Count(write => !write.IsCreate),
            plan.Invalid.Count,
            plan.Skipped.Count);

        return plan.ToResult(dryRun: false, rolledBack: false);
    }

    /// <summary>One planned write and how it should be reported.</summary>
    private readonly record struct PlannedWrite(
        Persistence.RuleBatchWrite Write,
        RuleImportEntryModel Descriptor,
        bool IsCreate);

    /// <summary>What an import would do, before anything is written.</summary>
    private sealed class ImportPlan
    {
        internal List<PlannedWrite> Writes { get; } = [];

        internal List<RuleImportEntryModel> Invalid { get; } = [];

        internal List<RuleImportEntryModel> Skipped { get; } = [];

        internal List<RuleDiagnosticModel> Diagnostics { get; } = [];

        internal RuleImportResultModel ToResult(bool dryRun, bool rolledBack) => new()
        {
            DryRun = dryRun,
            RolledBack = rolledBack,
            Created = Writes.Where(write => write.IsCreate).Select(write => write.Descriptor).ToArray(),
            Updated = Writes.Where(write => !write.IsCreate).Select(write => write.Descriptor).ToArray(),
            Invalid = Invalid,
            Skipped = Skipped,
            Diagnostics = Diagnostics,
        };

        /// <summary>Nothing was written because the batch was rejected.</summary>
        internal RuleImportResultModel Rejected() => Abandoned(
            "The import was abandoned because another rule in the payload is not valid here, "
            + "and nothing was written. Fix the reported rules, or turn off atomic import to "
            + "apply the valid ones.");

        /// <summary>Nothing was written because the transaction did not commit.</summary>
        internal RuleImportResultModel RolledBack() => Abandoned(
            "The import transaction did not commit, so nothing was written. Re-read the rules and "
            + "run the import again.");

        private RuleImportResultModel Abandoned(string reason)
        {
            var diagnostics = Diagnostics.ToList();
            diagnostics.Add(new RuleDiagnosticModel
            {
                Code = DiagnosticCodes.ImportRejected,
                Severity = nameof(DiagnosticSeverity.Error),
                Message = reason,
            });

            return new RuleImportResultModel
            {
                DryRun = false,
                RolledBack = true,
                Invalid = Invalid,
                Skipped = Skipped
                    .Concat(Writes.Select(write => WithReason(write.Descriptor, reason)))
                    .ToArray(),
                Diagnostics = diagnostics,
            };
        }
    }

    /// <summary>
    /// Works out what the import would do, writing nothing. Every check that can reject a
    /// rule happens here, so a dry run and a real run reach the same verdict.
    /// </summary>
    private async Task<ImportPlan> PlanAsync(
        RuleImportRequestModel request,
        CancellationToken cancellationToken)
    {
        var plan = new ImportPlan();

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

        var seenIds = new HashSet<Guid>();

        // Which properties the batch would hide and which it would require, so a conflict
        // across two rules is caught before either is stored.
        var hidden = new Dictionary<(Guid ContentType, Guid Property), string>();
        var required = new Dictionary<(Guid ContentType, Guid Property), string>();

        foreach (ExportedRuleModel entry in request.Payload.Rules)
        {
            cancellationToken.ThrowIfCancellationRequested();

            RuleImportEntryModel descriptor = new()
            {
                Id = entry.Id,
                Name = entry.Name,
                ContentTypeAlias = entry.ContentTypeAlias,
            };

            if (entry.Id != Guid.Empty && !seenIds.Add(entry.Id))
            {
                // Two entries with one id would apply in payload order and the second would
                // silently win. Refuse the payload instead.
                plan.Invalid.Add(WithReason(
                    descriptor,
                    $"The payload carries more than one rule with the id {entry.Id}."));

                plan.Diagnostics.Add(new RuleDiagnosticModel
                {
                    Code = DiagnosticCodes.DuplicateImportId,
                    Severity = nameof(DiagnosticSeverity.Error),
                    Message =
                        $"Two rules in this payload have the id {entry.Id}. Export again from a single "
                        + "source, or give one of them a new id.",
                    RuleId = entry.Id,
                    RuleName = entry.Name,
                });

                continue;
            }

            ContentTypeSchema? schema = await ResolveAsync(entry, byAlias, cancellationToken)
                .ConfigureAwait(false);

            if (schema is null)
            {
                plan.Invalid.Add(WithReason(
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
                // Already here and the administrator did not ask to replace it: skipped, not
                // invalid. The payload is fine; this rule is simply not wanted.
                plan.Skipped.Add(WithReason(
                    descriptor,
                    $"A rule with this id already exists (\"{existing.Name}\"). "
                        + "Enable overwrite to replace it."));
                continue;
            }

            PropertyRule candidate = Build(entry, schema, existing);

            // Cross-environment mapping: the destination gives the same properties different
            // keys, so references are remapped by key and then, if allowed, by alias. An
            // ambiguous or unresolvable reference rejects the rule rather than attaching it
            // to a property that only looks right.
            PropertyReferenceResolution resolution = PropertyReferenceResolver.Resolve(
                candidate,
                schema,
                request.AllowAliasFallback);

            plan.Diagnostics.AddRange(resolution.Diagnostics.Select(PropertyRuleMapperBridge.Map));

            if (!resolution.Resolved)
            {
                plan.Invalid.Add(WithReason(
                    descriptor,
                    "A property this rule refers to could not be resolved on this environment. "
                    + "The diagnostics name which."));
                continue;
            }

            candidate = resolution.Rule!;

            IReadOnlyList<RuleDiagnostic> findings = await _rules
                .ValidateAsync(candidate, cancellationToken)
                .ConfigureAwait(false);

            plan.Diagnostics.AddRange(findings.Select(PropertyRuleMapperBridge.Map));

            if (findings.Any(finding => finding.Severity == DiagnosticSeverity.Error))
            {
                // This is the bug a dry run existed to prevent and did not: the old code
                // reported such a rule as "created".
                plan.Invalid.Add(WithReason(
                    descriptor,
                    "The rule is not valid on this environment. The diagnostics say why."));
                continue;
            }

            if (CrossRuleConflict(candidate, hidden, required, plan))
            {
                plan.Invalid.Add(WithReason(
                    descriptor,
                    "This rule and another in the payload would leave the same property both "
                    + "hidden and required, which no editor could satisfy."));
                continue;
            }

            plan.Writes.Add(new PlannedWrite(
                new Persistence.RuleBatchWrite(candidate, existing?.Version),
                descriptor,
                existing is null));
        }

        return plan;
    }

    /// <summary>
    /// Records what this rule does to each target property and reports a clash with a rule
    /// already planned.
    /// <para>
    /// One rule that hides a property while another requires it is the one combination an
    /// editor cannot resolve: the property is invisible and the publish is blocked. The
    /// single-rule validator already refuses it inside one rule; this catches it across two,
    /// which is how it usually arrives — an import bringing a second rule set in.
    /// </para>
    /// </summary>
    private static bool CrossRuleConflict(
        PropertyRule candidate,
        Dictionary<(Guid, Guid), string> hidden,
        Dictionary<(Guid, Guid), string> required,
        ImportPlan plan)
    {
        var conflicted = false;

        foreach (RuleTarget target in candidate.Targets)
        {
            (Guid, Guid) key = (candidate.ContentTypeKey, target.Property.PropertyKey);

            bool hides = target.OnMatch.Visibility == VisibilityAction.Hide
                || target.OnMismatch.Visibility == VisibilityAction.Hide;

            bool requires = target.OnMatch.Validation == ValidationAction.Required
                || target.OnMismatch.Validation == ValidationAction.Required;

            if (hides && required.TryGetValue(key, out string? requiredBy))
            {
                conflicted = true;
                plan.Diagnostics.Add(Conflict(candidate, target, requiredBy, hides: true));
            }

            if (requires && hidden.TryGetValue(key, out string? hiddenBy))
            {
                conflicted = true;
                plan.Diagnostics.Add(Conflict(candidate, target, hiddenBy, hides: false));
            }

            if (hides)
            {
                hidden[key] = candidate.Name;
            }

            if (requires)
            {
                required[key] = candidate.Name;
            }
        }

        return conflicted;
    }

    private static RuleDiagnosticModel Conflict(
        PropertyRule candidate,
        RuleTarget target,
        string otherRuleName,
        bool hides)
    {
        string message = hides
            ? $"\"{candidate.Name}\" hides \"{target.Property.Alias}\", which \"{otherRuleName}\" in the "
              + "same payload makes required. A hidden, required property cannot be published."
            : $"\"{candidate.Name}\" makes \"{target.Property.Alias}\" required, which \"{otherRuleName}\" in "
              + "the same payload hides. A hidden, required property cannot be published.";

        return new RuleDiagnosticModel
        {
            Code = DiagnosticCodes.CrossRuleConflict,
            Severity = nameof(DiagnosticSeverity.Error),
            Message = message,
            RuleId = candidate.Id,
            RuleName = candidate.Name,
            ContentTypeKey = candidate.ContentTypeKey,
            PropertyKey = target.Property.PropertyKey,
            PropertyAlias = target.Property.Alias,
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
