using Microsoft.Extensions.Options;
using UMBFY.Umbraco.PropertyRules.Configuration;
using UMBFY.Umbraco.PropertyRules.Domain.Rules;
using UMBFY.Umbraco.PropertyRules.Domain.Schema;
using UMBFY.Umbraco.PropertyRules.Domain.ValueNormalization;
using UMBFY.Umbraco.PropertyRules.Evaluation;
using UMBFY.Umbraco.PropertyRules.Internal;
using UMBFY.Umbraco.PropertyRules.Services;
using Umbraco.Cms.Core.Models;

namespace UMBFY.Umbraco.PropertyRules.Validation;

/// <summary>
/// Evaluates rules against content that is about to be published and reports every
/// conditionally-required property with no value.
/// <para>
/// Walks the document's own properties, then every Block List and Block Grid value,
/// recursively, evaluating each block instance against its own Element Type's rules and its
/// own values. That is what makes two Journey Cards on one page validate independently
/// (ADR-0019 D3).
/// </para>
/// </summary>
public sealed class ContentRuleValidator : IContentRuleValidator
{
    /// <summary>
    /// How deep nested blocks are followed. Beyond this the validator stops rather than
    /// risking a stack overflow on a malformed or maliciously nested value; the default is
    /// far deeper than any editorially sane schema.
    /// </summary>
    public const int MaxBlockDepth = 10;

    private readonly IPropertyRuleService _rules;
    private readonly IContentTypeSchemaProvider _schema;
    private readonly IOptionsMonitor<PropertyRulesOptions> _options;

    /// <summary>Creates the validator.</summary>
    public ContentRuleValidator(
        IPropertyRuleService rules,
        IContentTypeSchemaProvider schema,
        IOptionsMonitor<PropertyRulesOptions> options)
    {
        _rules = Guard.NotNull(rules);
        _schema = Guard.NotNull(schema);
        _options = Guard.NotNull(options);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<PropertyRuleViolation>> ValidateAsync(
        IContent content,
        IReadOnlyList<string> cultures,
        CancellationToken cancellationToken = default)
    {
        Guard.NotNull(content);
        cultures ??= Array.Empty<string>();

        PropertyRulesOptions options = _options.CurrentValue;
        if (!options.Enabled || !options.EnforceOnPublish)
        {
            return Array.Empty<PropertyRuleViolation>();
        }

        var violations = new List<PropertyRuleViolation>();

        // Deduplicates across culture passes. Keyed by where the property is, not by which
        // pass found it, so a block exposed only to the last culture published still reports
        // its invariant properties exactly once.
        var seen = new HashSet<string>(StringComparer.Ordinal);

        // An invariant document is validated once with a null culture. A variant document is
        // validated once per culture going live.
        IReadOnlyList<string?> variants = cultures.Count == 0
            ? new string?[] { null }
            : cultures.Cast<string?>().ToArray();

        foreach (string? culture in variants)
        {
            cancellationToken.ThrowIfCancellationRequested();

            await ValidateDatasetAsync(
                    content,
                    content.ContentType.Key,
                    // Umbraco stores an invariant property's value under no culture at all,
                    // and IContent.GetValue(alias, "en-US") returns null for it. Asking for
                    // the culture regardless read every invariant property — block editors
                    // among them — as empty, so a variant document's blocks were never
                    // validated. The culture asked for therefore follows each property.
                    schema => alias => content.GetValue(
                        alias,
                        schema.FindByAlias(alias)?.VariesByCulture == true ? culture : null),
                    culture,
                    blockPath: Array.Empty<string>(),
                    inBlockSettings: false,
                    blockSettings: null,
                    depth: 0,
                    violations,
                    seen,
                    cancellationToken)
                .ConfigureAwait(false);
        }

        return violations;
    }

    private async Task ValidateDatasetAsync(
        IContent content,
        Guid contentTypeKey,
        Func<ContentTypeSchema, Func<string, object?>> lookupFactory,
        string? culture,
        IReadOnlyList<string> blockPath,
        bool inBlockSettings,
        IPropertyValueLookup? blockSettings,
        int depth,
        List<PropertyRuleViolation> violations,
        HashSet<string> seen,
        CancellationToken cancellationToken)
    {
        if (depth > MaxBlockDepth)
        {
            return;
        }

        ContentTypeSchema? schema = await _schema
            .GetAsync(contentTypeKey, cancellationToken)
            .ConfigureAwait(false);

        if (schema is null)
        {
            return;
        }

        Func<string, object?> valueByAlias = lookupFactory(schema);

        IReadOnlyList<PropertyRule> rules = await _rules
            .GetActiveForContentTypeAsync(contentTypeKey, cancellationToken)
            .ConfigureAwait(false);

        if (rules.Count > 0)
        {
            var lookup = new SchemaPropertyValueLookup(schema, valueByAlias, blockSettings);
            IReadOnlyDictionary<Guid, ResolvedPropertyState> states = RuleEvaluator.Resolve(rules, lookup);

            foreach (ResolvedPropertyState state in states.Values)
            {
                // Resolve() has already downgraded hidden-and-required, so a state that is
                // still Required is one an editor can actually satisfy.
                if (!state.Required)
                {
                    continue;
                }

                PropertyDefinition? property = schema.Find(state.PropertyKey);
                if (property is null)
                {
                    continue;
                }

                // An invariant property holds one value however many cultures are going
                // live, so its violation carries no culture and is reported once. Reporting
                // it per culture made one problem look like three.
                string? reportedCulture = property.VariesByCulture ? culture : null;

                if (!seen.Add(ViolationKey(blockPath, inBlockSettings, property.Key, reportedCulture)))
                {
                    continue;
                }

                object? raw = valueByAlias(property.Alias);

                // Emptiness is decided per property editor: an empty Multi URL Picker
                // persists as the string "[]" and an emptied Rich Text editor as
                // "<p></p>", both of which a blank-string test accepts.
                if (!PropertyValueEmptiness.IsEmpty(property.EditorAlias, raw))
                {
                    continue;
                }

                violations.Add(new PropertyRuleViolation
                {
                    ContentKey = content.Key,
                    ContentName = content.Name,
                    Culture = reportedCulture,
                    PropertyAlias = property.Alias,
                    PropertyKey = property.Key,
                    RuleId = state.RequiredByRuleId ?? Guid.Empty,
                    RuleName = state.RequiredByRuleName ?? string.Empty,
                    Message = string.IsNullOrWhiteSpace(state.ValidationMessage)
                        ? $"\"{property.Name}\" is required because of the rule \"{state.RequiredByRuleName}\"."
                        : state.ValidationMessage,
                    BlockPath = blockPath,
                    InBlockSettings = inBlockSettings,
                });
            }
        }

        // Descend into blocks whatever this dataset's own rules did: a document with no
        // rules of its own can still hold blocks whose Element Types have rules.
        foreach (PropertyDefinition property in schema.Properties)
        {
            cancellationToken.ThrowIfCancellationRequested();

            BlockReadResult read = BlockValueReader.ReadDetailed(valueByAlias(property.Alias));
            if (read.Elements.Count == 0)
            {
                continue;
            }

            foreach (BlockElement block in read.Elements)
            {
                // A block the culture being published does not have is not this publish's
                // business. Umbraco keeps every variant's blocks in one contentData bag, so
                // without this check publishing English reported requirements against
                // blocks that only exist in the Arabic variant.
                if (!block.IsExposedTo(culture))
                {
                    continue;
                }

                await ValidateBlockAsync(
                        content,
                        block,
                        property,
                        culture,
                        blockPath,
                        depth,
                        violations,
                        seen,
                        cancellationToken)
                    .ConfigureAwait(false);
            }
        }
    }

    /// <summary>
    /// Identity of a reported violation: which dataset, which property, which variant. Two
    /// culture passes that reach the same invariant property produce the same key.
    /// </summary>
    private static string ViolationKey(
        IReadOnlyList<string> blockPath,
        bool inBlockSettings,
        Guid propertyKey,
        string? culture) =>
        string.Join('\u001f', blockPath)
        + (inBlockSettings ? "\u001fsettings" : string.Empty)
        + '\u001f' + propertyKey.ToString("D")
        + '\u001f' + (culture ?? string.Empty);

    private async Task ValidateBlockAsync(
        IContent content,
        BlockElement block,
        PropertyDefinition property,
        string? culture,
        IReadOnlyList<string> blockPath,
        int depth,
        List<PropertyRuleViolation> violations,
        HashSet<string> seen,
        CancellationToken cancellationToken)
    {
        ContentTypeSchema? blockSchema = await _schema
            .GetAsync(block.ContentTypeKey, cancellationToken)
            .ConfigureAwait(false);

        string label = blockSchema is null
            ? $"{property.Name} › block {block.Index + 1}"
            : $"{property.Name} › {blockSchema.Name} ({block.Index + 1})";

        var path = blockPath.Append(label).ToArray();

        // Build the settings lookup first: content rules may have conditions scoped to the
        // block's settings, so the settings dataset has to be resolvable before the content
        // dataset is evaluated.
        IPropertyValueLookup? settingsLookup = null;
        if (block.Settings is { } settings)
        {
            ContentTypeSchema? settingsSchema = await _schema
                .GetAsync(settings.ContentTypeKey, cancellationToken)
                .ConfigureAwait(false);

            if (settingsSchema is not null)
            {
                settingsLookup = new SchemaPropertyValueLookup(
                    settingsSchema,
                    alias => BlockValueReader.ReadValue(settings.Values, alias, culture, segment: null));
            }
        }

        await ValidateDatasetAsync(
                content,
                block.ContentTypeKey,
                _ => alias => BlockValueReader.ReadValue(block.Values, alias, culture, segment: null),
                culture,
                path,
                inBlockSettings: false,
                settingsLookup,
                depth + 1,
                violations,
                seen,
                cancellationToken)
            .ConfigureAwait(false);

        // A block's settings Element Type can carry its own rules.
        if (block.Settings is { } settingsElement)
        {
            await ValidateDatasetAsync(
                    content,
                    settingsElement.ContentTypeKey,
                    _ => alias => BlockValueReader.ReadValue(settingsElement.Values, alias, culture, segment: null),
                    culture,
                        path,
                    inBlockSettings: true,
                    blockSettings: null,
                    depth + 1,
                    violations,
                    seen,
                    cancellationToken)
                .ConfigureAwait(false);
        }
    }
}
