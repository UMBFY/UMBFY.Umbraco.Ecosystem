using UMBFY.Umbraco.PropertyRules.Domain.Operators;

namespace UMBFY.Umbraco.PropertyRules.Validation;

/// <summary>
/// Which operators make sense for which property editor.
/// <para>
/// Drives both the rule builder (so an inapplicable operator is never offered) and the
/// validator (so an imported rule using one is reported). Editors are matched by their
/// schema alias; an editor this table does not know gets the universal set rather than
/// nothing, so a custom property editor is usable for visibility rules on day one.
/// </para>
/// </summary>
public static class OperatorApplicability
{
    /// <summary>Operators valid for every value, including an unknown editor.</summary>
    public static IReadOnlyList<ConditionOperator> Universal { get; } =
    [
        ConditionOperator.IsEmpty,
        ConditionOperator.IsNotEmpty,
        ConditionOperator.Equals,
        ConditionOperator.NotEquals,
    ];

    private static readonly ConditionOperator[] BooleanOps =
    [
        ConditionOperator.IsTrue,
        ConditionOperator.IsFalse,
        ConditionOperator.Equals,
        ConditionOperator.NotEquals,
    ];

    private static readonly ConditionOperator[] TextOps =
    [
        ConditionOperator.IsEmpty,
        ConditionOperator.IsNotEmpty,
        ConditionOperator.Equals,
        ConditionOperator.NotEquals,
        ConditionOperator.Contains,
        ConditionOperator.NotContains,
        ConditionOperator.StartsWith,
        ConditionOperator.EndsWith,
        ConditionOperator.MatchesRegex,
    ];

    private static readonly ConditionOperator[] NumericOps =
    [
        ConditionOperator.IsEmpty,
        ConditionOperator.IsNotEmpty,
        ConditionOperator.Equals,
        ConditionOperator.NotEquals,
        ConditionOperator.GreaterThan,
        ConditionOperator.GreaterThanOrEqual,
        ConditionOperator.LessThan,
        ConditionOperator.LessThanOrEqual,
        ConditionOperator.Between,
    ];

    private static readonly ConditionOperator[] DateOps =
    [
        ConditionOperator.IsEmpty,
        ConditionOperator.IsNotEmpty,
        ConditionOperator.Equals,
        ConditionOperator.NotEquals,
        ConditionOperator.Before,
        ConditionOperator.After,
        ConditionOperator.Between,
    ];

    private static readonly ConditionOperator[] CollectionOps =
    [
        ConditionOperator.IsEmpty,
        ConditionOperator.IsNotEmpty,
        ConditionOperator.ContainsAny,
        ConditionOperator.ContainsAll,
        ConditionOperator.ContainsNone,
        ConditionOperator.CountEquals,
        ConditionOperator.CountGreaterThan,
        ConditionOperator.CountLessThan,
    ];

    private static readonly ConditionOperator[] SingleChoiceOps =
    [
        ConditionOperator.IsEmpty,
        ConditionOperator.IsNotEmpty,
        ConditionOperator.Equals,
        ConditionOperator.NotEquals,
        ConditionOperator.Contains,
        ConditionOperator.NotContains,
    ];

    private static readonly ConditionOperator[] PickerOps =
    [
        ConditionOperator.IsEmpty,
        ConditionOperator.IsNotEmpty,
        ConditionOperator.Equals,
        ConditionOperator.NotEquals,
        ConditionOperator.ContainsAny,
        ConditionOperator.ContainsAll,
        ConditionOperator.ContainsNone,
        ConditionOperator.CountEquals,
        ConditionOperator.CountGreaterThan,
        ConditionOperator.CountLessThan,
    ];

    private static readonly Dictionary<string, ConditionOperator[]> ByEditorAlias =
        new(StringComparer.OrdinalIgnoreCase)
        {
            ["Umbraco.TrueFalse"] = BooleanOps,

            ["Umbraco.TextBox"] = TextOps,
            ["Umbraco.TextArea"] = TextOps,
            ["Umbraco.RichText"] = TextOps,
            ["Umbraco.Label"] = TextOps,
            ["Umbraco.EmailAddress"] = TextOps,
            ["Umbraco.MarkdownEditor"] = TextOps,
            ["Umbraco.ColorPicker"] = SingleChoiceOps,
            ["Umbraco.ColorPicker.EyeDropper"] = SingleChoiceOps,

            ["Umbraco.Integer"] = NumericOps,
            ["Umbraco.Decimal"] = NumericOps,
            ["Umbraco.Slider"] = NumericOps,

            ["Umbraco.DateTime"] = DateOps,

            ["Umbraco.DropDown.Flexible"] = PickerOps,
            ["Umbraco.CheckBoxList"] = CollectionOps,
            ["Umbraco.RadioButtonList"] = SingleChoiceOps,
            ["Umbraco.Tags"] = CollectionOps,

            ["Umbraco.ContentPicker"] = PickerOps,
            ["Umbraco.MultiNodeTreePicker"] = PickerOps,
            ["Umbraco.MediaPicker3"] = PickerOps,
            ["Umbraco.MemberPicker"] = PickerOps,
            ["Umbraco.MultiUrlPicker"] = PickerOps,
            ["Umbraco.UserPicker"] = PickerOps,

            ["Umbraco.BlockList"] = CollectionOps,
            ["Umbraco.BlockGrid"] = CollectionOps,
            ["Umbraco.MultipleTextstring"] = CollectionOps,
        };

    /// <summary>
    /// Operators offered for an editor. An unknown editor gets <see cref="Universal"/>:
    /// enough to drive visibility and editability rules, and nothing that would compare a
    /// value shape the engine cannot reason about.
    /// </summary>
    public static IReadOnlyList<ConditionOperator> For(string? editorAlias) =>
        !string.IsNullOrWhiteSpace(editorAlias) && ByEditorAlias.TryGetValue(editorAlias, out ConditionOperator[]? ops)
            ? ops
            : Universal;

    /// <summary>True when an operator is offered for an editor.</summary>
    public static bool IsApplicable(string? editorAlias, ConditionOperator op) =>
        For(editorAlias).Contains(op);

    /// <summary>Every editor alias this table knows, for documentation and tests.</summary>
    public static IReadOnlyCollection<string> KnownEditorAliases => ByEditorAlias.Keys;
}
