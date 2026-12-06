using System.Text.Json.Nodes;
using Microsoft.Extensions.Options;
using UMBFY.Umbraco.PropertyRules.Configuration;
using UMBFY.Umbraco.PropertyRules.Domain.Rules;
using UMBFY.Umbraco.PropertyRules.Domain.Schema;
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
public sealed class ContentRuleValidator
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

    /// <summary>
    /// Validates one document for the cultures being published.
    /// </summary>
    /// <param name="content">The content being published.</param>
    /// <param name="cultures">
    /// Cultures being published. Pass an empty list for invariant content; a variant
    /// document is only validated for the cultures actually going live, so publishing
    /// English is not blocked by an incomplete Arabic variant.
    /// </param>
    /// <param name="cancellationToken">Cancellation token.</param>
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
                    alias => content.GetValue(alias, culture),
                    culture,
                    blockPath: Array.Empty<string>(),
                    inBlockSettings: false,
                    blockSettings: null,
                    depth: 0,
                    violations,
                    cancellationToken)
                .ConfigureAwait(false);
        }

        return violations;
    }

    private async Task ValidateDatasetAsync(
        IContent content,
        Guid contentTypeKey,
        Func<string, object?> valueByAlias,
        string? culture,
        IReadOnlyList<string> blockPath,
        bool inBlockSettings,
        IPropertyValueLookup? blockSettings,
        int depth,
        List<PropertyRuleViolation> violations,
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

                object? raw = valueByAlias(property.Alias);
                if (!ValueIsEmpty(raw))
                {
                    continue;
                }

                violations.Add(new PropertyRuleViolation
                {
                    ContentKey = content.Key,
                    ContentName = content.Name,
                    Culture = culture,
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

            IReadOnlyList<BlockElement> blocks = BlockValueReader.Read(valueByAlias(property.Alias));
            if (blocks.Count == 0)
            {
                continue;
            }

            foreach (BlockElement block in blocks)
            {
                await ValidateBlockAsync(
                        content,
                        block,
                        property,
                        culture,
                        blockPath,
                        depth,
                        violations,
                        cancellationToken)
                    .ConfigureAwait(false);
            }
        }
    }

    private async Task ValidateBlockAsync(
        IContent content,
        BlockElement block,
        PropertyDefinition property,
        string? culture,
        IReadOnlyList<string> blockPath,
        int depth,
        List<PropertyRuleViolation> violations,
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
                alias => BlockValueReader.ReadValue(block.Values, alias, culture, segment: null),
                culture,
                path,
                inBlockSettings: false,
                settingsLookup,
                depth + 1,
                violations,
                cancellationToken)
            .ConfigureAwait(false);

        // A block's settings Element Type can carry its own rules.
        if (block.Settings is { } settingsElement)
        {
            await ValidateDatasetAsync(
                    content,
                    settingsElement.ContentTypeKey,
                    alias => BlockValueReader.ReadValue(settingsElement.Values, alias, culture, segment: null),
                    culture,
                    path,
                    inBlockSettings: true,
                    blockSettings: null,
                    depth + 1,
                    violations,
                    cancellationToken)
                .ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Whether a value counts as "not filled in" for a conditional requirement.
    /// <para>
    /// Deliberately stricter than <c>ValueNormalizer</c>'s notion of empty in one respect: a
    /// boolean <c>false</c> is a real answer to a yes/no question, so a required True/False
    /// property is satisfied by false. Treating false as empty would make "required" mean
    /// "must be ticked", which is not what the action says.
    /// </para>
    /// </summary>
    private static bool ValueIsEmpty(object? raw)
    {
        switch (raw)
        {
            case null:
                return true;
            case bool:
                return false;
            case string text:
                return string.IsNullOrWhiteSpace(text);
            case JsonArray array:
                return array.Count == 0;
        }

        Domain.ValueNormalization.NormalizedValue normalized =
            Domain.ValueNormalization.ValueNormalizer.Normalize(raw);

        return normalized.IsEmpty;
    }
}
