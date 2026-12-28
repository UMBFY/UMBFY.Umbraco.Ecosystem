using UMBFY.Umbraco.PropertyRules.Domain.Conditions;
using UMBFY.Umbraco.PropertyRules.Domain.Rules;
using UMBFY.Umbraco.PropertyRules.Serialization;

namespace UMBFY.Umbraco.PropertyRules.Persistence;

/// <summary>Maps between <see cref="PropertyRuleDto"/> and <see cref="PropertyRule"/>.</summary>
public static class PropertyRuleDtoMapper
{
    /// <summary>
    /// Rebuilds the domain rule from a row. A row whose specification JSON is missing or
    /// malformed still maps, with an empty condition tree and no targets, so the
    /// administrator can see and repair it in the UI; the diagnostics pass reports it.
    /// </summary>
    public static PropertyRule ToDomain(PropertyRuleDto dto)
    {
        ArgumentNullException.ThrowIfNull(dto);

        RuleSpecificationDocument? document = RuleSpecificationMapper.Deserialize(dto.Specification);

        RuleConditionGroup condition = document is null
            ? new RuleConditionGroup(ConditionLogic.And)
            : RuleSpecificationMapper.ToDomain(document.Condition);

        RuleTarget[] targets = document is null
            ? Array.Empty<RuleTarget>()
            : document.Targets
                .Select(RuleSpecificationMapper.ToDomain)
                .Where(target => target is not null)
                .Select(target => target!)
                .ToArray();

        return new PropertyRule(dto.Id, dto.ContentTypeKey, dto.Name, condition, targets)
        {
            SchemaVersion = dto.SchemaVersion,
            ContentTypeAlias = dto.ContentTypeAlias,
            Description = dto.Description,
            Enabled = dto.Enabled,
            Priority = dto.Priority,
            CreatedUtc = new DateTimeOffset(DateTime.SpecifyKind(dto.CreatedUtc, DateTimeKind.Utc)),
            UpdatedUtc = new DateTimeOffset(DateTime.SpecifyKind(dto.UpdatedUtc, DateTimeKind.Utc)),
            Version = dto.Version,
        };
    }

    /// <summary>Projects a domain rule to a row.</summary>
    public static PropertyRuleDto ToDto(PropertyRule rule) => new()
    {
        Id = rule.Id,
        ContentTypeKey = rule.ContentTypeKey,
        ContentTypeAlias = Truncate(rule.ContentTypeAlias, 255),
        Name = Truncate(rule.Name, 255),
        Description = rule.Description is null ? null : Truncate(rule.Description, 1000),
        Enabled = rule.Enabled,
        Priority = rule.Priority,
        SchemaVersion = rule.SchemaVersion,
        Specification = RuleSpecificationMapper.Serialize(RuleSpecificationMapper.ToDocument(rule)),
        CreatedUtc = rule.CreatedUtc.UtcDateTime,
        UpdatedUtc = rule.UpdatedUtc.UtcDateTime,
        Version = rule.Version,
    };

    /// <summary>
    /// Derives the reference rows for a rule: one per distinct source property and one per
    /// distinct target property. Rewritten whole on every save.
    /// </summary>
    public static IReadOnlyList<PropertyRuleTargetDto> ToReferenceRows(PropertyRule rule)
    {
        ArgumentNullException.ThrowIfNull(rule);

        var rows = new List<PropertyRuleTargetDto>();

        foreach (RuleCondition condition in rule.Condition.Flatten()
            .GroupBy(condition => condition.Source.PropertyKey)
            .Select(group => group.First()))
        {
            rows.Add(new PropertyRuleTargetDto
            {
                RuleId = rule.Id,
                PropertyKey = condition.Source.PropertyKey,
                PropertyAlias = Truncate(condition.Source.Alias, 255),
                ReferenceKind = 0,
            });
        }

        foreach (RuleTarget target in rule.Targets
            .GroupBy(target => target.Property.PropertyKey)
            .Select(group => group.First()))
        {
            rows.Add(new PropertyRuleTargetDto
            {
                RuleId = rule.Id,
                PropertyKey = target.Property.PropertyKey,
                PropertyAlias = Truncate(target.Property.Alias, 255),
                ReferenceKind = 1,
            });
        }

        return rows;
    }

    private static string Truncate(string value, int max) =>
        value.Length <= max ? value : value[..max];
}
