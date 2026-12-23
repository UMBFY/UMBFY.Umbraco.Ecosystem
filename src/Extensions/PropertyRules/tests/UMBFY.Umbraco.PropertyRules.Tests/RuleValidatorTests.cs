using UMBFY.Umbraco.PropertyRules.Diagnostics;
using UMBFY.Umbraco.PropertyRules.Domain.Actions;
using UMBFY.Umbraco.PropertyRules.Domain.Conditions;
using UMBFY.Umbraco.PropertyRules.Domain.Operators;
using UMBFY.Umbraco.PropertyRules.Domain.Rules;
using UMBFY.Umbraco.PropertyRules.Domain.Schema;
using Xunit;

namespace UMBFY.Umbraco.PropertyRules.Tests;

public sealed class RuleValidatorTests
{
    [Fact]
    public void MissingContentType_IsReportedAndStopsFurtherChecks()
    {
        IReadOnlyList<RuleDiagnostic> findings = Validation.RuleValidator.Validate(Rule(), schema: null);

        RuleDiagnostic finding = Assert.Single(findings);
        Assert.Equal(DiagnosticCodes.MissingContentType, finding.Code);
        Assert.Equal(DiagnosticSeverity.Error, finding.Severity);
    }

    [Fact]
    public void MissingTargetProperty_IsReported()
    {
        PropertyRule rule = Rule(targets: [Target("goneAway")]);

        Assert.Contains(
            Validation.RuleValidator.Validate(rule, TestSchema.JourneyCard()),
            finding => finding.Code == DiagnosticCodes.MissingProperty
                && finding.PropertyAlias == "goneAway");
    }

    [Fact]
    public void HiddenAndRequiredOnTheSameBranch_IsAnError()
    {
        PropertyRule rule = Rule(targets:
        [
            new RuleTarget(
                Reference("link"),
                new PropertyActionSet { Visibility = VisibilityAction.Hide, Validation = ValidationAction.Required }),
        ]);

        Assert.Contains(
            Validation.RuleValidator.Validate(rule, TestSchema.JourneyCard()),
            finding => finding.Code == DiagnosticCodes.HiddenAndRequired
                && finding.Severity == DiagnosticSeverity.Error);
    }

    [Fact]
    public void HidingAProperty_TheContentTypeMarksMandatory_IsAnError()
    {
        // The trap this package exists to prevent: Umbraco still requires a value for a
        // property the editor cannot see, so the document becomes unpublishable.
        ContentTypeSchema schema = TestSchema.JourneyCard(
            TestSchema.Property("link", "Umbraco.MultiUrlPicker", mandatory: true));

        PropertyRule rule = Rule(targets:
        [
            new RuleTarget(Reference("link"), new PropertyActionSet { Visibility = VisibilityAction.Hide }),
        ]);

        RuleDiagnostic finding = Assert.Single(
            Validation.RuleValidator.Validate(rule, schema),
            f => f.Code == DiagnosticCodes.NativeMandatoryConflict && f.Severity == DiagnosticSeverity.Error);

        Assert.Contains("Mandatory", finding.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void ConditionalOptional_OnANativelyMandatoryProperty_IsAWarning()
    {
        ContentTypeSchema schema = TestSchema.JourneyCard(
            TestSchema.Property("link", "Umbraco.MultiUrlPicker", mandatory: true));

        PropertyRule rule = Rule(targets:
        [
            new RuleTarget(Reference("link"), new PropertyActionSet { Validation = ValidationAction.Optional }),
        ]);

        Assert.Contains(
            Validation.RuleValidator.Validate(rule, schema),
            finding => finding.Code == DiagnosticCodes.NativeMandatoryConflict
                && finding.Severity == DiagnosticSeverity.Warning);
    }

    [Fact]
    public void DuplicateTarget_IsAnError()
    {
        PropertyRule rule = Rule(targets: [Target("link"), Target("link")]);

        Assert.Contains(
            Validation.RuleValidator.Validate(rule, TestSchema.JourneyCard()),
            finding => finding.Code == DiagnosticCodes.DuplicateTarget);
    }

    [Fact]
    public void SelfReference_IsAWarning()
    {
        PropertyRule rule = Rule(
            condition: Group("displayLink", ConditionOperator.IsTrue),
            targets: [Target("displayLink")]);

        Assert.Contains(
            Validation.RuleValidator.Validate(rule, TestSchema.JourneyCard()),
            finding => finding.Code == DiagnosticCodes.SelfReference);
    }

    [Fact]
    public void InvalidRegexPattern_IsReportedAtConfigurationTime()
    {
        PropertyRule rule = Rule(
            condition: Group("title", ConditionOperator.MatchesRegex, "([a-z"),
            targets: [Target("link")]);

        Assert.Contains(
            Validation.RuleValidator.Validate(rule, TestSchema.JourneyCard()),
            finding => finding.Code == DiagnosticCodes.InvalidRegex);
    }

    [Fact]
    public void OverlongRegexPattern_IsRejected()
    {
        PropertyRule rule = Rule(
            condition: Group("title", ConditionOperator.MatchesRegex, new string('a', 600)),
            targets: [Target("link")]);

        Assert.Contains(
            Validation.RuleValidator.Validate(rule, TestSchema.JourneyCard()),
            finding => finding.Code == DiagnosticCodes.InvalidRegex);
    }

    [Fact]
    public void InapplicableOperator_IsAWarningNotAnError()
    {
        // greaterThan on a Multi URL Picker still evaluates, against a normalized
        // projection, so it warns rather than blocking the save.
        PropertyRule rule = Rule(
            condition: Group("link", ConditionOperator.GreaterThan, "5"),
            targets: [Target("linkTitle")]);

        Assert.Contains(
            Validation.RuleValidator.Validate(rule, TestSchema.JourneyCard()),
            finding => finding.Code == DiagnosticCodes.OperatorNotApplicable
                && finding.Severity == DiagnosticSeverity.Warning);
    }

    [Fact]
    public void EmptyCondition_AndNoTargets_AreWarnings()
    {
        PropertyRule rule = Rule(condition: new RuleConditionGroup(ConditionLogic.And), targets: []);

        IReadOnlyList<RuleDiagnostic> findings = Validation.RuleValidator.Validate(
            rule,
            TestSchema.JourneyCard());

        Assert.Contains(findings, finding => finding.Code == DiagnosticCodes.EmptyCondition);
        Assert.Contains(findings, finding => finding.Code == DiagnosticCodes.NoTargets);
    }

    [Fact]
    public void TwoRulesWithOppositeActions_AreReportedWithTheWinner()
    {
        PropertyRule hides = Rule(
            id: Guid.Parse("11111111-1111-4111-8111-111111111111"),
            name: "Hides",
            priority: 10,
            targets: [new RuleTarget(Reference("link"), new PropertyActionSet { Visibility = VisibilityAction.Hide })]);

        PropertyRule shows = Rule(
            id: Guid.Parse("22222222-2222-4222-8222-222222222222"),
            name: "Shows",
            priority: 20,
            targets: [new RuleTarget(Reference("link"), new PropertyActionSet { Visibility = VisibilityAction.Show })]);

        RuleDiagnostic finding = Assert.Single(
            Validation.RuleValidator.ValidateSet([hides, shows], TestSchema.JourneyCard()),
            f => f.Code == DiagnosticCodes.ConflictingAction);

        // The higher priority rule is applied last and therefore wins.
        Assert.Equal("Shows", finding.RuleName);
    }

    [Fact]
    public void DisabledRules_AreNotConsideredForConflicts()
    {
        PropertyRule hides = Rule(
            name: "Hides",
            targets: [new RuleTarget(Reference("link"), new PropertyActionSet { Visibility = VisibilityAction.Hide })]);

        PropertyRule shows = Rule(
            id: Guid.Parse("33333333-3333-4333-8333-333333333333"),
            name: "Shows",
            enabled: false,
            targets: [new RuleTarget(Reference("link"), new PropertyActionSet { Visibility = VisibilityAction.Show })]);

        Assert.DoesNotContain(
            Validation.RuleValidator.ValidateSet([hides, shows], TestSchema.JourneyCard()),
            finding => finding.Code == DiagnosticCodes.ConflictingAction);
    }

    [Fact]
    public void DiagnosticMessages_NeverContainAContentValue()
    {
        // Diagnostics are logged, so they must carry schema names only.
        const string Secret = "super-secret-editorial-value";

        PropertyRule rule = Rule(
            condition: Group("title", ConditionOperator.Equals, Secret),
            targets: [Target("goneAway")]);

        Assert.All(
            Validation.RuleValidator.Validate(rule, TestSchema.JourneyCard()),
            finding => Assert.DoesNotContain(Secret, finding.Message, StringComparison.Ordinal));
    }

    private static PropertyReference Reference(string alias) => new(TestSchema.Key(alias), alias);

    private static RuleTarget Target(string alias) =>
        new(Reference(alias), new PropertyActionSet { Visibility = VisibilityAction.Show });

    private static RuleConditionGroup Group(string alias, ConditionOperator op, params string[] values) =>
        new(ConditionLogic.And, [new RuleCondition(Reference(alias), op, values)]);

    private static PropertyRule Rule(
        Guid? id = null,
        string name = "Display Link Configuration",
        bool enabled = true,
        int priority = 100,
        RuleConditionGroup? condition = null,
        IReadOnlyList<RuleTarget>? targets = null) =>
        new(
            id ?? Guid.Parse("44444444-4444-4444-8444-444444444444"),
            TestSchema.Key("journeyCard"),
            name,
            condition ?? Group("displayLink", ConditionOperator.IsTrue),
            targets ?? [Target("link")])
        {
            Enabled = enabled,
            Priority = priority,
            ContentTypeAlias = "journeyCard",
        };
}
