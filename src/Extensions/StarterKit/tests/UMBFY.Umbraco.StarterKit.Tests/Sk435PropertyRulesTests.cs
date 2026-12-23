using UMBFY.Umbraco.StarterKit.Components.Schema;
using UMBFY.Umbraco.StarterKit.PropertyRules;
using Xunit;

namespace UMBFY.Umbraco.StarterKit.Tests;

/// <summary>
/// The intro and outro rules this package writes for UMBFY Property Rules (#435). Umbraco hides no property on
/// another property's value, so the switches alone leave their fields on screen; these rules are what an
/// administrator imports to change that.
/// </summary>
public sealed class Sk435PropertyRulesTests
{
    private static readonly Guid CardsKey = Guid.Parse("11111111-0000-4000-8000-000000000001");
    private static readonly Guid PlainKey = Guid.Parse("11111111-0000-4000-8000-000000000002");

    private static RuleElement Full(Guid key, string alias) => new(key, alias, new Dictionary<string, Guid>
    {
        [ComponentSchemaAliases.ShowIntroAlias] = Guid.Parse("22222222-0000-4000-8000-000000000001"),
        ["heading"] = Guid.Parse("22222222-0000-4000-8000-000000000002"),
        ["description"] = Guid.Parse("22222222-0000-4000-8000-000000000003"),
        [ComponentSchemaAliases.ShowOutroAlias] = Guid.Parse("22222222-0000-4000-8000-000000000004"),
        [ComponentSchemaAliases.OutroHeadingAlias] = Guid.Parse("22222222-0000-4000-8000-000000000005"),
        [ComponentSchemaAliases.OutroDescriptionAlias] = Guid.Parse("22222222-0000-4000-8000-000000000006"),
        [ComponentSchemaAliases.OutroButtonsAlias] = Guid.Parse("22222222-0000-4000-8000-000000000007"),
    });

    [Fact]
    public void Writes_one_intro_and_one_outro_rule_for_an_element_that_has_both()
    {
        RulesExport export = StarterKitPropertyRules.Build([Full(CardsKey, "umbfyCardsContent")], DateTimeOffset.UnixEpoch);

        Assert.Equal(2, export.Rules.Count);
        Assert.All(export.Rules, rule =>
        {
            Assert.Equal(CardsKey, rule.ContentTypeKey);
            Assert.Equal("umbfyCardsContent", rule.ContentTypeAlias);
            Assert.True(rule.Enabled);
            Assert.Equal(StarterKitPropertyRules.RuleSchemaVersion, rule.Specification.SchemaVersion);
            Assert.Equal("and", rule.Specification.Condition.Logic);
            Assert.Single(rule.Specification.Condition.Conditions);
        });

        // "Show outro" is off by default, so "is ticked" is right. "Show intro" is on unless turned off and an
        // untouched block stores nothing, which Property Rules reads as not ticked: the intro rule fires only on an
        // explicit off ("equals false" never matches an empty value).
        RuleCondition outro = export.Rules.Select(r => r.Specification.Condition.Conditions[0])
            .Single(c => c.PropertyAlias == ComponentSchemaAliases.ShowOutroAlias);
        Assert.Equal("isTrue", outro.Operator);
        RuleCondition intro = export.Rules.Select(r => r.Specification.Condition.Conditions[0])
            .Single(c => c.PropertyAlias == ComponentSchemaAliases.ShowIntroAlias);
        Assert.Equal("equals", intro.Operator);
        Assert.Equal(["false"], intro.Values);
    }

    [Fact]
    public void The_intro_rule_hides_the_heading_and_the_text_under_it_when_turned_off_and_shows_them_otherwise()
    {
        ExportedRule intro = StarterKitPropertyRules
            .Build([Full(CardsKey, "umbfyCardsContent")], DateTimeOffset.UnixEpoch)
            .Rules.Single(r => r.Specification.Condition.Conditions[0].PropertyAlias == ComponentSchemaAliases.ShowIntroAlias);

        Assert.Equal(["heading", "description"], intro.Specification.Targets.Select(t => t.PropertyAlias));
        Assert.All(intro.Specification.Targets, target =>
        {
            // The condition is "turned off", so a match hides and anything else (on, or never set) shows.
            Assert.Equal("hide", target.OnMatch.Visibility);
            Assert.Equal("show", target.OnMismatch.Visibility);

            // Hiding a field must not make it required or read-only: the rule governs what is on screen and
            // nothing else, so a block that is switched off still publishes.
            Assert.Equal("noChange", target.OnMatch.Validation);
            Assert.Equal("noChange", target.OnMismatch.Validation);
            Assert.Equal("noChange", target.OnMatch.Editability);
            Assert.Equal("noChange", target.OnMismatch.Editability);
        });
    }

    [Fact]
    public void The_outro_rule_covers_the_three_fields_the_outro_owns()
    {
        ExportedRule outro = StarterKitPropertyRules
            .Build([Full(CardsKey, "umbfyCardsContent")], DateTimeOffset.UnixEpoch)
            .Rules.Single(r => r.Specification.Condition.Conditions[0].PropertyAlias == ComponentSchemaAliases.ShowOutroAlias);

        Assert.Equal(
            [
                ComponentSchemaAliases.OutroHeadingAlias,
                ComponentSchemaAliases.OutroDescriptionAlias,
                ComponentSchemaAliases.OutroButtonsAlias,
            ],
            outro.Specification.Targets.Select(t => t.PropertyAlias));
    }

    [Fact]
    public void A_rule_never_names_a_field_the_element_does_not_have()
    {
        RuleElement headingOnly = new(PlainKey, "umbfyPlainContent", new Dictionary<string, Guid>
        {
            [ComponentSchemaAliases.ShowIntroAlias] = Guid.Parse("33333333-0000-4000-8000-000000000001"),
            ["heading"] = Guid.Parse("33333333-0000-4000-8000-000000000002"),
        });

        RulesExport export = StarterKitPropertyRules.Build([headingOnly], DateTimeOffset.UnixEpoch);

        ExportedRule rule = Assert.Single(export.Rules);
        Assert.Equal(["heading"], rule.Specification.Targets.Select(t => t.PropertyAlias));
    }

    [Fact]
    public void An_element_without_the_switches_gets_no_rule()
    {
        RuleElement bare = new(PlainKey, "umbfyBare", new Dictionary<string, Guid>
        {
            ["heading"] = Guid.Parse("44444444-0000-4000-8000-000000000001"),
        });

        Assert.Empty(StarterKitPropertyRules.Build([bare], DateTimeOffset.UnixEpoch).Rules);
    }

    [Fact]
    public void A_rule_id_is_the_same_every_time_so_importing_twice_updates_rather_than_duplicates()
    {
        RulesExport first = StarterKitPropertyRules.Build([Full(CardsKey, "umbfyCardsContent")], DateTimeOffset.UnixEpoch);
        RulesExport again = StarterKitPropertyRules.Build([Full(CardsKey, "umbfyCardsContent")], DateTimeOffset.UtcNow);

        Assert.Equal(first.Rules.Select(r => r.Id), again.Rules.Select(r => r.Id));
        Assert.Equal(2, first.Rules.Select(r => r.Id).Distinct().Count());
        Assert.DoesNotContain(Guid.Empty, first.Rules.Select(r => r.Id));
    }

    [Fact]
    public void Two_elements_never_share_a_rule_id()
    {
        RulesExport export = StarterKitPropertyRules.Build(
            [Full(CardsKey, "umbfyCardsContent"), Full(PlainKey, "umbfyPlainContent")],
            DateTimeOffset.UnixEpoch);

        Assert.Equal(4, export.Rules.Select(r => r.Id).Distinct().Count());
    }
}
