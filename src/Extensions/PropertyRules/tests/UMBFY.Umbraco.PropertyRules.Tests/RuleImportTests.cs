using Microsoft.Extensions.Logging.Abstractions;
using UMBFY.Umbraco.PropertyRules.Api.Models;
using UMBFY.Umbraco.PropertyRules.Diagnostics;
using UMBFY.Umbraco.PropertyRules.Domain.Conditions;
using UMBFY.Umbraco.PropertyRules.Domain.Rules;
using UMBFY.Umbraco.PropertyRules.Domain.Schema;
using UMBFY.Umbraco.PropertyRules.Serialization;
using UMBFY.Umbraco.PropertyRules.Services;
using Xunit;

namespace UMBFY.Umbraco.PropertyRules.Tests;

/// <summary>
/// Import: it is a transaction, and a dry run has to reach the same verdict as a real run.
/// <para>
/// Rules used to be applied one at a time as the payload was read, so an entry that failed
/// in the middle left half a rule set behind with no way to tell which rules were new. A
/// dry run also reported a rule as "created" that a real run would reject, which made the
/// preview worse than no preview.
/// </para>
/// </summary>
public sealed class RuleImportTests
{
    private static readonly Guid JourneyCard = TestSchema.Key("journeyCard");

    [Fact]
    public async Task AValidPayloadIsCreated()
    {
        (RuleTransferService service, StubRuleService rules) = Service();

        RuleImportResultModel result = await service.ImportAsync(Request(Exported()), actor: null);

        Assert.Single(result.Created);
        Assert.Empty(result.Invalid);
        Assert.Empty(result.Skipped);
        Assert.False(result.RolledBack);
        Assert.Single(rules.BatchWrites);
    }

    [Fact]
    public async Task ADryRunWritesNothing()
    {
        (RuleTransferService service, StubRuleService rules) = Service();

        RuleImportResultModel result = await service.ImportAsync(
            Request(Exported(), dryRun: true),
            actor: null);

        Assert.True(result.DryRun);
        Assert.Single(result.Created);
        Assert.Equal(0, rules.BatchCalls);
    }

    [Fact]
    public async Task ADryRunReportsAnInvalidRuleAsInvalidNotAsCreated()
    {
        Guid id = Guid.Parse("55555555-5555-4555-8555-555555555555");
        (RuleTransferService service, StubRuleService rules) = Service();

        rules.Findings[id] =
        [
            new RuleDiagnostic
            {
                Code = DiagnosticCodes.HiddenAndRequired,
                Severity = DiagnosticSeverity.Error,
                Message = "Hidden and required on the same branch.",
            },
        ];

        RuleImportResultModel result = await service.ImportAsync(
            Request(Exported(id: id), dryRun: true),
            actor: null);

        Assert.Empty(result.Created);
        Assert.Single(result.Invalid);
        Assert.Contains("not valid on this environment", result.Invalid[0].Reason!, StringComparison.Ordinal);
    }

    [Fact]
    public async Task OneInvalidRuleAbandonsTheWholeBatch()
    {
        Guid bad = Guid.Parse("55555555-5555-4555-8555-555555555555");
        Guid good = Guid.Parse("66666666-6666-4666-8666-666666666666");

        (RuleTransferService service, StubRuleService rules) = Service();

        rules.Findings[bad] =
        [
            new RuleDiagnostic
            {
                Code = DiagnosticCodes.HiddenAndRequired,
                Severity = DiagnosticSeverity.Error,
                Message = "Hidden and required on the same branch.",
            },
        ];

        RuleImportResultModel result = await service.ImportAsync(
            Request(Exported(id: good), Exported(id: bad)),
            actor: null);

        Assert.True(result.RolledBack);
        Assert.Single(result.Invalid);

        // The valid rule is reported as skipped with the batch reason, not as created.
        Assert.Empty(result.Created);
        Assert.Contains("abandoned", Assert.Single(result.Skipped).Reason!, StringComparison.Ordinal);

        // Nothing was even attempted: the plan is complete before the first write.
        Assert.Equal(0, rules.BatchCalls);
        Assert.Contains(
            result.Diagnostics,
            diagnostic => diagnostic.Code == DiagnosticCodes.ImportRejected);
    }

    [Fact]
    public async Task NonAtomicImportAppliesTheValidRulesAndReportsTheRest()
    {
        Guid bad = Guid.Parse("55555555-5555-4555-8555-555555555555");
        Guid good = Guid.Parse("66666666-6666-4666-8666-666666666666");

        (RuleTransferService service, StubRuleService rules) = Service();

        rules.Findings[bad] =
        [
            new RuleDiagnostic
            {
                Code = DiagnosticCodes.HiddenAndRequired,
                Severity = DiagnosticSeverity.Error,
                Message = "Hidden and required on the same branch.",
            },
        ];

        RuleImportRequestModel request = Request(Exported(id: good), Exported(id: bad));
        request.Atomic = false;

        RuleImportResultModel result = await service.ImportAsync(request, actor: null);

        Assert.False(result.RolledBack);
        Assert.Single(result.Created);
        Assert.Single(result.Invalid);
        Assert.Equal(good, Assert.Single(rules.BatchWrites).Rule.Id);
    }

    [Fact]
    public async Task ATransactionThatDoesNotCommitIsReportedAsRolledBack()
    {
        (RuleTransferService service, StubRuleService rules) = Service();
        rules.FailBatch = true;

        RuleImportResultModel result = await service.ImportAsync(Request(Exported()), actor: null);

        Assert.True(result.RolledBack);
        Assert.Empty(result.Created);
        Assert.Contains("did not commit", Assert.Single(result.Skipped).Reason!, StringComparison.Ordinal);
        Assert.Empty(rules.BatchWrites);
    }

    [Fact]
    public async Task AFaultDuringTheWriteIsReportedAsRolledBackNotAsSuccess()
    {
        (RuleTransferService service, StubRuleService rules) = Service();
        rules.BatchFault = new InvalidOperationException("constraint violation");

        RuleImportResultModel result = await service.ImportAsync(Request(Exported()), actor: null);

        Assert.True(result.RolledBack);
        Assert.Empty(result.Created);
        Assert.Empty(rules.BatchWrites);
    }

    [Fact]
    public async Task ADuplicateIdInThePayloadIsRefused()
    {
        Guid id = Guid.Parse("55555555-5555-4555-8555-555555555555");
        (RuleTransferService service, _) = Service();

        RuleImportResultModel result = await service.ImportAsync(
            Request(Exported(id: id), Exported(id: id, name: "Second copy"), dryRun: true),
            actor: null);

        Assert.Single(result.Created);
        Assert.Single(result.Invalid);
        Assert.Contains(
            result.Diagnostics,
            diagnostic => diagnostic.Code == DiagnosticCodes.DuplicateImportId);
    }

    [Fact]
    public async Task AnExistingRuleIsSkippedUnlessOverwriteIsAskedFor()
    {
        Guid id = Guid.Parse("44444444-4444-4444-8444-444444444444");
        (RuleTransferService service, StubRuleService rules) = Service(Stored(id));

        RuleImportResultModel result = await service.ImportAsync(
            Request(Exported(id: id), dryRun: true),
            actor: null);

        // Skipped, not invalid: the payload is fine, this rule is simply not wanted.
        Assert.Empty(result.Invalid);
        Assert.Contains("already exists", Assert.Single(result.Skipped).Reason!, StringComparison.Ordinal);
        Assert.Equal(0, rules.BatchCalls);
    }

    [Fact]
    public async Task AnExistingRuleIsUpdatedAtItsCurrentVersionWhenOverwriteIsAskedFor()
    {
        Guid id = Guid.Parse("44444444-4444-4444-8444-444444444444");
        (RuleTransferService service, StubRuleService rules) = Service(Stored(id, version: 7));

        RuleImportRequestModel request = Request(Exported(id: id));
        request.Overwrite = true;

        RuleImportResultModel result = await service.ImportAsync(request, actor: null);

        Assert.Single(result.Updated);

        // The write carries the version it expects to replace, so a concurrent edit between
        // the plan and the commit loses the race instead of silently winning it.
        Assert.Equal(7, Assert.Single(rules.BatchWrites).ExpectedVersion);
    }

    [Fact]
    public async Task TwoRulesThatWouldLeaveAPropertyHiddenAndRequiredAreRefused()
    {
        (RuleTransferService service, _) = Service();

        ExportedRuleModel requires = Exported(
            id: Guid.Parse("66666666-6666-4666-8666-666666666666"),
            name: "Require the link",
            validation: "required");

        ExportedRuleModel hides = Exported(
            id: Guid.Parse("77777777-7777-4777-8777-777777777777"),
            name: "Hide the link",
            visibility: "hide");

        RuleImportResultModel result = await service.ImportAsync(
            Request(requires, hides, dryRun: true),
            actor: null);

        Assert.Single(result.Invalid);
        Assert.Contains(
            result.Diagnostics,
            diagnostic => diagnostic.Code == DiagnosticCodes.CrossRuleConflict);
    }

    // ------------------------------------------------- cross-environment property mapping

    [Fact]
    public void APropertyWhoseKeyIsUnknownHere_IsRefusedWithoutAliasFallback()
    {
        PropertyRule rule = RuleTargeting(Guid.Parse("88888888-8888-4888-8888-888888888888"), "link");

        PropertyReferenceResolution resolution = PropertyReferenceResolver.Resolve(
            rule,
            TestSchema.JourneyCard(),
            allowAliasFallback: false);

        Assert.False(resolution.Resolved);
        Assert.Contains(
            resolution.Diagnostics,
            diagnostic => diagnostic.Code == DiagnosticCodes.PropertyUnresolved);
    }

    [Fact]
    public void APropertyWhoseKeyIsUnknownHere_IsMatchedByAliasWhenAllowed()
    {
        // The cross-environment case: the same Document Type on another installation gives
        // its properties different keys.
        PropertyRule rule = RuleTargeting(Guid.Parse("88888888-8888-4888-8888-888888888888"), "link");

        PropertyReferenceResolution resolution = PropertyReferenceResolver.Resolve(
            rule,
            TestSchema.JourneyCard(),
            allowAliasFallback: true);

        Assert.True(resolution.Resolved);
        Assert.Equal(TestSchema.Key("link"), resolution.Rule!.Targets[0].Property.PropertyKey);

        // Matching by alias is reported, not silent.
        Assert.Contains(
            resolution.Diagnostics,
            diagnostic => diagnostic.Code == DiagnosticCodes.PropertyMatchedByAlias
                && diagnostic.Severity == DiagnosticSeverity.Warning);
    }

    [Fact]
    public void AnAliasThatNamesNoProperty_IsRefusedRatherThanGuessed()
    {
        PropertyRule rule = RuleTargeting(Guid.Parse("88888888-8888-4888-8888-888888888888"), "goneAway");

        PropertyReferenceResolution resolution = PropertyReferenceResolver.Resolve(
            rule,
            TestSchema.JourneyCard(),
            allowAliasFallback: true);

        Assert.False(resolution.Resolved);
        Assert.Contains(
            resolution.Diagnostics,
            diagnostic => diagnostic.Code == DiagnosticCodes.PropertyUnresolved);
    }

    [Fact]
    public void AnAmbiguousAlias_IsRefusedRatherThanAttachedToOneOfThem()
    {
        // Two properties with one alias should not exist, but a restored or hand-edited
        // content type can carry them. Attaching the rule to whichever came first would
        // change site behaviour invisibly.
        var schema = new ContentTypeSchema
        {
            Key = JourneyCard,
            Alias = "journeyCard",
            Name = "Journey Card",
            IsElement = true,
            Properties =
            [
                TestSchema.Property("displayLink", "Umbraco.TrueFalse"),
                TestSchema.Property("link", "Umbraco.MultiUrlPicker"),
                TestSchema.Property("link", "Umbraco.MultiUrlPicker") with
                {
                    Key = Guid.Parse("aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa"),
                    IsInherited = true,
                },
            ],
        };

        PropertyRule rule = RuleTargeting(Guid.Parse("88888888-8888-4888-8888-888888888888"), "link");

        PropertyReferenceResolution resolution = PropertyReferenceResolver.Resolve(
            rule,
            schema,
            allowAliasFallback: true);

        Assert.False(resolution.Resolved);
        Assert.Contains(
            resolution.Diagnostics,
            diagnostic => diagnostic.Code == DiagnosticCodes.PropertyAmbiguous);
    }

    [Fact]
    public void AnInheritedCompositionProperty_ResolvesLikeAnyOther()
    {
        ContentTypeSchema schema = TestSchema.JourneyCard(
            TestSchema.Property("link", "Umbraco.MultiUrlPicker", inherited: true));

        PropertyRule rule = RuleTargeting(Guid.Parse("88888888-8888-4888-8888-888888888888"), "link");

        PropertyReferenceResolution resolution = PropertyReferenceResolver.Resolve(
            rule,
            schema,
            allowAliasFallback: true);

        Assert.True(resolution.Resolved);
        Assert.Equal(TestSchema.Key("link"), resolution.Rule!.Targets[0].Property.PropertyKey);
    }

    [Fact]
    public void AConditionSourceIsRemappedToo()
    {
        PropertyRule rule = new(
            Guid.Parse("44444444-4444-4444-8444-444444444444"),
            JourneyCard,
            "Display Link Configuration",
            new RuleConditionGroup(
                ConditionLogic.And,
                [
                    new RuleCondition(
                        new PropertyReference(
                            Guid.Parse("99999999-9999-4999-8999-999999999999"),
                            "displayLink"),
                        Domain.Operators.ConditionOperator.IsTrue,
                        []),
                ]),
            [
                new RuleTarget(
                    new PropertyReference(TestSchema.Key("link"), "link"),
                    new Domain.Actions.PropertyActionSet { Visibility = VisibilityAction.Show }),
            ]);

        PropertyReferenceResolution resolution = PropertyReferenceResolver.Resolve(
            rule,
            TestSchema.JourneyCard(),
            allowAliasFallback: true);

        Assert.True(resolution.Resolved);
        Assert.Equal(
            TestSchema.Key("displayLink"),
            resolution.Rule!.Condition.Conditions[0].Source.PropertyKey);
    }

    // --------------------------------------------------------------------------- set-up

    private static (RuleTransferService Service, StubRuleService Rules) Service(params PropertyRule[] stored)
    {
        var rules = new StubRuleService(stored);

        var service = new RuleTransferService(
            rules,
            new StubSchemaProvider(TestSchema.JourneyCard()),
            NullLogger<RuleTransferService>.Instance);

        return (service, rules);
    }

    private static PropertyRule Stored(Guid id, int version = 1) =>
        new(
            id,
            JourneyCard,
            "Already here",
            new RuleConditionGroup(
                ConditionLogic.And,
                [
                    new RuleCondition(
                        new PropertyReference(TestSchema.Key("displayLink"), "displayLink"),
                        Domain.Operators.ConditionOperator.IsTrue,
                        []),
                ]),
            [
                new RuleTarget(
                    new PropertyReference(TestSchema.Key("link"), "link"),
                    new Domain.Actions.PropertyActionSet { Visibility = VisibilityAction.Show }),
            ])
        {
            ContentTypeAlias = "journeyCard",
            Version = version,
        };

    private static PropertyRule RuleTargeting(Guid propertyKey, string alias) =>
        new(
            Guid.Parse("44444444-4444-4444-8444-444444444444"),
            JourneyCard,
            "Display Link Configuration",
            new RuleConditionGroup(
                ConditionLogic.And,
                [
                    new RuleCondition(
                        new PropertyReference(TestSchema.Key("displayLink"), "displayLink"),
                        Domain.Operators.ConditionOperator.IsTrue,
                        []),
                ]),
            [
                new RuleTarget(
                    new PropertyReference(propertyKey, alias),
                    new Domain.Actions.PropertyActionSet { Visibility = VisibilityAction.Show }),
            ])
        {
            ContentTypeAlias = "journeyCard",
        };

    private static ExportedRuleModel Exported(
        Guid? id = null,
        string name = "Display Link Configuration",
        string visibility = "show",
        string validation = "noChange") => new()
        {
            Id = id ?? Guid.Parse("55555555-5555-4555-8555-555555555555"),
            ContentTypeKey = JourneyCard,
            ContentTypeAlias = "journeyCard",
            Name = name,
            Enabled = true,
            Priority = 100,
            Specification = new RuleSpecificationDocument
            {
                Condition = new ConditionGroupDocument
                {
                    Logic = "and",
                    Conditions =
                    [
                        new ConditionDocument
                        {
                            PropertyKey = TestSchema.Key("displayLink"),
                            PropertyAlias = "displayLink",
                            Operator = "isTrue",
                        },
                    ],
                },
                Targets =
                [
                    new RuleTargetDocument
                    {
                        PropertyKey = TestSchema.Key("link"),
                        PropertyAlias = "link",
                        OnMatch = new ActionSetDocument
                        {
                            Visibility = visibility,
                            Validation = validation,
                        },
                    },
                ],
            },
        };

    private static RuleImportRequestModel Request(
        ExportedRuleModel first,
        ExportedRuleModel? second = null,
        bool dryRun = false) => new()
        {
            DryRun = dryRun,
            Payload = new RuleExportModel
            {
                FormatVersion = 1,
                Rules = second is null ? [first] : [first, second],
            },
        };
}
