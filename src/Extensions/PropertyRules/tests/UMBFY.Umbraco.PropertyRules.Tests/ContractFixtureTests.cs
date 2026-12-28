using System.Globalization;
using System.Text.Json.Nodes;
using UMBFY.Umbraco.PropertyRules.Domain.Actions;
using UMBFY.Umbraco.PropertyRules.Domain.Conditions;
using UMBFY.Umbraco.PropertyRules.Domain.Operators;
using UMBFY.Umbraco.PropertyRules.Domain.Rules;
using UMBFY.Umbraco.PropertyRules.Domain.ValueNormalization;
using UMBFY.Umbraco.PropertyRules.Evaluation;
using Xunit;

namespace UMBFY.Umbraco.PropertyRules.Tests;

/// <summary>
/// The C# half of the client/server contract. Every case in the shared fixtures runs here
/// and in the Vitest suite; a case that passes in one and not the other fails CI.
/// </summary>
public sealed class ContractFixtureTests
{
    public static TheoryData<string> NormalizationCases => CaseNames("normalization.json");

    public static TheoryData<string> OperatorCases => CaseNames("operators.json");

    public static TheoryData<string> ResolutionCases => CaseNames("resolution.json");

    public static TheoryData<string> EmptinessCases => CaseNames("emptiness.json");

    [Theory]
    [MemberData(nameof(NormalizationCases))]
    public void Normalization_MatchesFixture(string caseName)
    {
        JsonNode node = Case("normalization.json", caseName);

        NormalizedValue actual = ValueNormalizer.Normalize(FixtureLoader.ToRawValue(node["raw"]));
        JsonNode expected = node["expect"]
            ?? throw new InvalidOperationException("Fixture case has no 'expect'.");

        string expectedKind = expected["kind"]!.GetValue<string>();
        Assert.Equal(expectedKind, KindName(actual.Kind));

        switch (expectedKind)
        {
            case "boolean":
                Assert.Equal(expected["boolean"]!.GetValue<bool>(), actual.Boolean);
                break;

            case "number":
                // Held as a string in the fixture so neither side loses precision to a
                // double on the way in.
                Assert.Equal(
                    decimal.Parse(expected["number"]!.GetValue<string>(), CultureInfo.InvariantCulture),
                    actual.Number);
                break;

            case "date":
                Assert.Equal(
                    DateTimeOffset.Parse(
                        expected["date"]!.GetValue<string>(),
                        CultureInfo.InvariantCulture,
                        DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal),
                    actual.Date);
                break;

            case "text":
                Assert.Equal(expected["text"]!.GetValue<string>(), actual.Text);
                break;

            case "collection":
                Assert.Equal(
                    ((JsonArray)expected["items"]!).Select(item => item!.GetValue<string>()).ToArray(),
                    actual.Items.ToArray());
                break;

            case "empty":
                Assert.True(actual.IsEmpty);
                break;

            default:
                throw new InvalidOperationException($"Fixture uses unknown kind '{expectedKind}'.");
        }
    }

    [Theory]
    [MemberData(nameof(OperatorCases))]
    public void Operator_MatchesFixture(string caseName)
    {
        JsonNode node = Case("operators.json", caseName);

        Assert.True(
            OperatorNames.TryParse(FixtureLoader.RequiredString(node, "operator"), out ConditionOperator op),
            $"Fixture names operator '{node["operator"]}', which the registry does not know.");

        NormalizedValue value = ValueNormalizer.Normalize(FixtureLoader.ToRawValue(node["raw"]));
        bool actual = OperatorEvaluator.Evaluate(op, value, FixtureLoader.StringArray(node, "values"));

        Assert.Equal(node["expect"]!.GetValue<bool>(), actual);
    }

    [Theory]
    [MemberData(nameof(ResolutionCases))]
    public void Resolution_MatchesFixture(string caseName)
    {
        JsonNode node = Case("resolution.json", caseName);

        var values = new Dictionary<Guid, object?>();
        if (node["properties"] is JsonObject properties)
        {
            foreach (KeyValuePair<string, JsonNode?> entry in properties)
            {
                values[FixtureLoader.KeyForAlias(entry.Key)] = FixtureLoader.ToRawValue(entry.Value);
            }
        }

        PropertyRule[] rules = ((JsonArray)node["rules"]!)
            .Select((rule, index) => BuildRule(rule!, index))
            .ToArray();

        IReadOnlyDictionary<Guid, ResolvedPropertyState> states =
            RuleEvaluator.Resolve(rules, new DictionaryPropertyValueLookup(values));

        var expected = (JsonObject)node["expect"]!;

        // An empty "expect" asserts that nothing was touched at all, which is how the
        // fixtures pin down that a no-op target produces no guard.
        Assert.Equal(expected.Count, states.Count);

        foreach (KeyValuePair<string, JsonNode?> entry in expected)
        {
            Guid key = FixtureLoader.KeyForAlias(entry.Key);
            Assert.True(states.ContainsKey(key), $"No resolved state for '{entry.Key}'.");

            ResolvedPropertyState state = states[key];
            var want = (JsonObject)entry.Value!;

            AssertBool(want, "hidden", state.Hidden, entry.Key);
            AssertBool(want, "required", state.Required, entry.Key);
            AssertBool(want, "writeDenied", state.WriteDenied, entry.Key);
            AssertBool(want, "readOnly", state.ReadOnly, entry.Key);
            AssertBool(want, "hiddenAndRequiredConflict", state.HiddenAndRequiredConflict, entry.Key);

            if (want.TryGetPropertyValue("validationMessage", out JsonNode? message))
            {
                Assert.Equal(
                    message is null ? null : message.GetValue<string>(),
                    state.ValidationMessage);
            }
        }
    }

    private static void AssertBool(JsonObject want, string property, bool actual, string alias)
    {
        if (want.TryGetPropertyValue(property, out JsonNode? node) && node is not null)
        {
            Assert.Equal(node.GetValue<bool>(), actual);
        }
    }

    private static PropertyRule BuildRule(JsonNode node, int index)
    {
        string name = node["name"]?.GetValue<string>() ?? $"rule-{index}";

        RuleTarget[] targets = node["targets"] is JsonArray array
            ? array.Select(BuildTarget).ToArray()
            : [];

        return new PropertyRule(
            // A deterministic id per position, so the priority tie-break is stable and the
            // TypeScript side can reproduce the same ordering.
            FixtureLoader.KeyForAlias($"rule:{index}:{name}"),
            FixtureLoader.KeyForAlias("fixtureContentType"),
            name,
            BuildGroup(node["condition"]),
            targets)
        {
            Enabled = node["enabled"]?.GetValue<bool>() ?? true,
            Priority = node["priority"]?.GetValue<int>() ?? 0,
        };
    }

    private static RuleConditionGroup BuildGroup(JsonNode? node)
    {
        if (node is null)
        {
            return new RuleConditionGroup(ConditionLogic.And);
        }

        ConditionLogic logic = node["logic"]?.GetValue<string>() switch
        {
            "or" => ConditionLogic.Or,
            "not" => ConditionLogic.Not,
            _ => ConditionLogic.And,
        };

        RuleCondition[] conditions = node["conditions"] is JsonArray list
            ? list.Select(BuildCondition).ToArray()
            : [];

        RuleConditionGroup[] groups = node["groups"] is JsonArray nested
            ? nested.Select(BuildGroup).ToArray()
            : [];

        return new RuleConditionGroup(logic, conditions, groups);
    }

    private static RuleCondition BuildCondition(JsonNode? node)
    {
        string alias = node!["propertyAlias"]!.GetValue<string>();

        Assert.True(
            OperatorNames.TryParse(node["operator"]?.GetValue<string>(), out ConditionOperator op),
            $"Fixture names operator '{node["operator"]}', which the registry does not know.");

        return new RuleCondition(
            new PropertyReference(FixtureLoader.KeyForAlias(alias), alias),
            op,
            FixtureLoader.StringArray(node, "values"));
    }

    private static RuleTarget BuildTarget(JsonNode? node)
    {
        string alias = node!["propertyAlias"]!.GetValue<string>();

        return new RuleTarget(
            new PropertyReference(FixtureLoader.KeyForAlias(alias), alias),
            BuildActions(node["onMatch"]),
            BuildActions(node["onMismatch"]));
    }

    /// <summary>
    /// Property-editor-aware emptiness. The same corpus runs in Vitest, so an editor family
    /// handled on one side and not the other fails CI.
    /// </summary>
    [Theory]
    [MemberData(nameof(EmptinessCases))]
    public void Emptiness_MatchesFixture(string caseName)
    {
        JsonNode node = Case("emptiness.json", caseName);

        string? editor = node["editor"] is JsonValue value && value.TryGetValue(out string? alias)
            ? alias
            : null;

        bool expected = node["expect"]!.GetValue<bool>();
        bool actual = PropertyValueEmptiness.IsEmpty(editor, FixtureLoader.ToRawValue(node["raw"]));

        Assert.Equal(expected, actual);
    }

    private static PropertyActionSet BuildActions(JsonNode? node)
    {
        if (node is null)
        {
            return PropertyActionSet.None;
        }

        return new PropertyActionSet
        {
            Visibility = node["visibility"]?.GetValue<string>() switch
            {
                "show" => VisibilityAction.Show,
                "hide" => VisibilityAction.Hide,
                _ => VisibilityAction.NoChange,
            },
            Validation = node["validation"]?.GetValue<string>() switch
            {
                "required" => ValidationAction.Required,
                "optional" => ValidationAction.Optional,
                _ => ValidationAction.NoChange,
            },
            Editability = node["editability"]?.GetValue<string>() switch
            {
                "editable" => EditabilityAction.Editable,
                "disabled" => EditabilityAction.Disabled,
                "readOnly" => EditabilityAction.ReadOnly,
                _ => EditabilityAction.NoChange,
            },
            ValidationMessage = node["validationMessage"]?.GetValue<string>(),
            WarningMessage = node["warningMessage"]?.GetValue<string>(),
            HelpMessage = node["helpMessage"]?.GetValue<string>(),
        };
    }

    private static string KindName(NormalizedValueKind kind) => kind switch
    {
        NormalizedValueKind.Boolean => "boolean",
        NormalizedValueKind.Number => "number",
        NormalizedValueKind.Date => "date",
        NormalizedValueKind.Text => "text",
        NormalizedValueKind.Collection => "collection",
        _ => "empty",
    };

    private static TheoryData<string> CaseNames(string fileName)
    {
        var data = new TheoryData<string>();

        foreach (JsonNode? node in FixtureLoader.LoadCases(fileName))
        {
            data.Add(node!["name"]!.GetValue<string>());
        }

        return data;
    }

    private static JsonNode Case(string fileName, string caseName) =>
        FixtureLoader.LoadCases(fileName)
            .First(node => node!["name"]!.GetValue<string>() == caseName)!;
}
