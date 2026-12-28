using Umbraco.Cms.Core.Packaging;
using Umbraco.Cms.Infrastructure.Migrations;

namespace UMBFY.Umbraco.PropertyRules.Persistence;

/// <summary>
/// Package migration plan. Steps are append-only and each is idempotent, so an upgrade
/// never drops or rewrites a stored rule (ADR-0019 D5).
/// </summary>
public sealed class PropertyRulesPackageMigrationPlan : PackageMigrationPlan
{
    /// <summary>Creates the plan.</summary>
    public PropertyRulesPackageMigrationPlan()
        : base(PropertyRulesConstants.PackageId, PropertyRulesConstants.PackageTitle, "Property Rules")
    {
    }

    /// <inheritdoc />
    protected override void DefinePlan() =>
        From(string.Empty)
            .To<CreatePropertyRulesTables>("property-rules-v1");
}

/// <summary>PR-01 baseline: the rule header and reference tables.</summary>
public sealed class CreatePropertyRulesTables : AsyncMigrationBase
{
    /// <summary>Creates the migration.</summary>
    public CreatePropertyRulesTables(IMigrationContext context)
        : base(context)
    {
    }

    /// <inheritdoc />
    protected override Task MigrateAsync()
    {
        if (!TableExists(PropertyRulesConstants.RulesTableName))
        {
            Create.Table<PropertyRuleDto>().Do();
        }

        if (!TableExists(PropertyRulesConstants.RuleTargetsTableName))
        {
            Create.Table<PropertyRuleTargetDto>().Do();
        }

        return Task.CompletedTask;
    }
}
