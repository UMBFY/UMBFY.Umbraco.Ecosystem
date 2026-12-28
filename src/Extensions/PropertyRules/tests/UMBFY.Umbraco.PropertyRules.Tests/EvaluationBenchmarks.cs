using System.Diagnostics;
using UMBFY.Umbraco.PropertyRules.Domain.Actions;
using UMBFY.Umbraco.PropertyRules.Domain.Conditions;
using UMBFY.Umbraco.PropertyRules.Domain.Operators;
using UMBFY.Umbraco.PropertyRules.Domain.Rules;
using UMBFY.Umbraco.PropertyRules.Evaluation;
using Xunit;
using Xunit.Abstractions;

namespace UMBFY.Umbraco.PropertyRules.Tests;

/// <summary>
/// Measures the evaluation engine at the sizes the specification asks about: a hundred
/// rules over a hundred properties, many block instances on one page, and several cultures.
/// <para>
/// These are measurements, not guesses. Each test prints what it measured, and the numbers
/// recorded in docs/packages/PropertyRules/STATUS.md come from running them. The assertions
/// are deliberately loose — roughly two orders of magnitude above what the engine actually
/// costs — so they catch an algorithmic regression (an accidental O(n²), a per-rule
/// allocation storm) without turning into a flaky test on a loaded CI runner.
/// </para>
/// </summary>
public sealed class EvaluationBenchmarks
{
    private const int Warmup = 50;
    private const int Iterations = 500;

    private readonly ITestOutputHelper _output;

    public EvaluationBenchmarks(ITestOutputHelper output) => _output = output;

    [Fact]
    public void AcceptanceScenario_IsEffectivelyFree()
    {
        PropertyRule[] rules = [AcceptanceRule()];
        IPropertyValueLookup lookup = Values(("displayLink", true));

        double micros = Measure(() => RuleEvaluator.Resolve(rules, lookup));

        _output.WriteLine($"acceptance scenario (1 rule, 3 targets): {micros:F2} us per resolve");
        Assert.True(micros < 500, $"one rule should not cost {micros:F2} us");
    }

    [Fact]
    public void HundredRulesOverHundredProperties()
    {
        PropertyRule[] rules = ManyRules(100);
        IPropertyValueLookup lookup = ManyValues(100);

        double micros = Measure(() => RuleEvaluator.Resolve(rules, lookup));

        _output.WriteLine($"100 rules / 100 properties: {micros:F2} us per resolve");
        Assert.True(micros < 20_000, $"100 rules should not cost {micros:F2} us");
    }

    [Fact]
    public void HundredRulesScaleLinearly_NotQuadratically()
    {
        // The guard against an accidental O(n²): ten times the rules must not cost
        // anything like a hundred times the work.
        // Built outside the measured block, so this times evaluation and not fixture
        // construction.
        PropertyRule[] few = ManyRules(10);
        PropertyRule[] many = ManyRules(100);
        IPropertyValueLookup lookup = ManyValues(100);

        double ten = Measure(() => RuleEvaluator.Resolve(few, lookup));
        double hundred = Measure(() => RuleEvaluator.Resolve(many, lookup));

        double ratio = hundred / Math.Max(ten, 0.0001);
        _output.WriteLine($"10 rules: {ten:F2} us; 100 rules: {hundred:F2} us; ratio {ratio:F1}x");
        Assert.True(ratio < 30, $"scaling from 10 to 100 rules cost {ratio:F1}x, which is not linear");
    }

    [Fact]
    public void FiftyBlockInstancesOnOnePage()
    {
        // Each block instance resolves its own rules against its own values, which is what
        // a page full of blocks actually does.
        PropertyRule[] rules = ManyRules(20);
        IPropertyValueLookup[] instances = Enumerable.Range(0, 50)
            .Select(i => ManyValues(100, flip: i % 2 == 0))
            .ToArray();

        double micros = Measure(() =>
        {
            foreach (IPropertyValueLookup instance in instances)
            {
                RuleEvaluator.Resolve(rules, instance);
            }
        });

        _output.WriteLine($"50 block instances x 20 rules: {micros:F2} us per page, "
            + $"{micros / 50:F2} us per instance");
        Assert.True(micros < 100_000, $"a page of 50 blocks should not cost {micros:F2} us");
    }

    [Fact]
    public void FiveCulturesOfTheSameDocument()
    {
        PropertyRule[] rules = ManyRules(100);
        IPropertyValueLookup[] cultures = Enumerable.Range(0, 5)
            .Select(i => ManyValues(100, flip: i % 2 == 0))
            .ToArray();

        double micros = Measure(() =>
        {
            foreach (IPropertyValueLookup culture in cultures)
            {
                RuleEvaluator.Resolve(rules, culture);
            }
        });

        _output.WriteLine($"5 cultures x 100 rules: {micros:F2} us per document, "
            + $"{micros / 5:F2} us per culture");
        Assert.True(micros < 100_000, $"five cultures should not cost {micros:F2} us");
    }

    [Fact]
    public void DeeplyNestedConditionGroups()
    {
        // Twenty levels of nesting, far past anything the editor builds, to show the
        // recursion costs what it should and does not blow the stack.
        RuleConditionGroup condition = Nested(20);
        PropertyRule[] rules =
        [
            new PropertyRule(Id(1), ContentType, "nested", condition, [ShowTarget(1)])
            {
                Enabled = true, Priority = 100, ContentTypeAlias = "benchmark",
            },
        ];
        IPropertyValueLookup lookup = ManyValues(100);

        double micros = Measure(() => RuleEvaluator.Resolve(rules, lookup));

        _output.WriteLine($"20 nested condition groups: {micros:F2} us per resolve");
        Assert.True(micros < 5_000, $"nested groups should not cost {micros:F2} us");
    }

    private static double Measure(Action work)
    {
        for (int i = 0; i < Warmup; i++)
        {
            work();
        }

        var stopwatch = Stopwatch.StartNew();
        for (int i = 0; i < Iterations; i++)
        {
            work();
        }

        stopwatch.Stop();
        return stopwatch.Elapsed.TotalMilliseconds * 1000 / Iterations;
    }

    // --- fixtures -------------------------------------------------------------------

    private static readonly Guid ContentType = Guid.Parse("b0000000-0000-4000-8000-000000000000");

    // Offset by one: index 0 would otherwise produce Guid.Empty, which the domain
    // rightly refuses as a property key.
    private static Guid Id(int index) =>
        new([.. BitConverter.GetBytes(index + 1), .. new byte[12]]);

    private static Guid PropertyKey(int index) =>
        new([.. new byte[12], .. BitConverter.GetBytes(index + 1)]);

    private static PropertyReference Reference(int index) =>
        new(PropertyKey(index), $"property{index}");

    private static RuleTarget ShowTarget(int index) =>
        new(
            Reference(index),
            new PropertyActionSet { Visibility = VisibilityAction.Show },
            new PropertyActionSet { Visibility = VisibilityAction.Hide });

    /// <summary>One rule per property, each reading a different property than it targets.</summary>
    private static PropertyRule[] ManyRules(int count) => Enumerable.Range(0, count)
        .Select(i => new PropertyRule(
            Id(i),
            ContentType,
            $"rule {i}",
            new RuleConditionGroup(
                ConditionLogic.And,
                [new RuleCondition(Reference((i + 1) % 100), ConditionOperator.IsNotEmpty, [])]),
            [ShowTarget(i)])
        {
            Enabled = true,
            Priority = 100 + i,
            ContentTypeAlias = "benchmark",
        })
        .ToArray();

    private static RuleConditionGroup Nested(int depth)
    {
        RuleConditionGroup group = new(
            ConditionLogic.And,
            [new RuleCondition(Reference(0), ConditionOperator.IsNotEmpty, [])]);

        for (int i = 0; i < depth; i++)
        {
            group = new RuleConditionGroup(ConditionLogic.And, [], [group]);
        }

        return group;
    }

    /// <summary>Half the properties carry a value, so conditions resolve both ways.</summary>
    private static IPropertyValueLookup ManyValues(int count, bool flip = false) =>
        new DictionaryPropertyValueLookup(Enumerable.Range(0, count).ToDictionary(
            PropertyKey,
            i => (i % 2 == 0) != flip ? (object?)$"value {i}" : null));

    private static PropertyRule AcceptanceRule()
    {
        PropertyReference displayLink = new(
            Guid.Parse("0a1e1003-0000-4000-8000-000000000003"), "displayLink");

        return new PropertyRule(
            Id(1),
            ContentType,
            "Show link fields when Display Link is on",
            new RuleConditionGroup(
                ConditionLogic.And,
                [new RuleCondition(displayLink, ConditionOperator.IsTrue, [])]),
            [ShowTarget(1), ShowTarget(2), ShowTarget(3)])
        {
            Enabled = true,
            Priority = 100,
            ContentTypeAlias = "journeyCard",
        };
    }

    private static IPropertyValueLookup Values(params (string Alias, object? Value)[] values) =>
        new DictionaryPropertyValueLookup(values.ToDictionary(
            pair => pair.Alias == "displayLink"
                ? Guid.Parse("0a1e1003-0000-4000-8000-000000000003")
                : PropertyKey(pair.Alias.GetHashCode(StringComparison.Ordinal)),
            pair => pair.Value));
}
