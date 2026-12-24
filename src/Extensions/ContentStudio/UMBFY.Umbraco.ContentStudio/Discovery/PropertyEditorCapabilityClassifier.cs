using Umbraco.Cms.Core;
using Umbraco.Cms.Core.PropertyEditors;
using UMBFY.Umbraco.ContentStudio.Discovery.Models;

namespace UMBFY.Umbraco.ContentStudio.Discovery;

/// <summary>
/// Maps Umbraco property editor aliases to Content Studio capability kinds.
/// Unknown / custom editors are reported as unsupported; serialization is never guessed.
/// </summary>
public sealed class PropertyEditorCapabilityClassifier
{
    public PropertyCapability Classify(
        string alias,
        string name,
        Guid dataTypeKey,
        string propertyEditorAlias,
        bool mandatory,
        string? validationRegExp,
        string? variations,
        object? configurationObject,
        Guid propertyTypeKey = default,
        DateTimeOffset? dataTypeUpdatedUtc = null,
        string? description = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(alias);
        ArgumentException.ThrowIfNullOrWhiteSpace(propertyEditorAlias);

        (string kind, bool supported, string? reason) = Map(propertyEditorAlias);
        PropertyEditorConstraints? constraints = supported
            ? ReadConstraints(configurationObject)
            : null;

        return new PropertyCapability
        {
            Key = propertyTypeKey,
            Alias = alias,
            Name = name,
            Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim(),
            DataTypeKey = dataTypeKey,
            DataTypeUpdatedUtc = dataTypeUpdatedUtc,
            PropertyEditorAlias = propertyEditorAlias,
            Kind = kind,
            Supported = supported,
            UnsupportedReason = reason,
            Mandatory = mandatory,
            ValidationRegExp = validationRegExp,
            Variations = variations,
            Constraints = constraints,
        };
    }

    public static (string Kind, bool Supported, string? Reason) Map(string propertyEditorAlias)
    {
        if (string.IsNullOrWhiteSpace(propertyEditorAlias))
        {
            return (PropertyEditorKind.Unknown, false, "Property editor alias is missing.");
        }

        string alias = propertyEditorAlias.Trim();
        return alias switch
        {
            Constants.PropertyEditors.Aliases.TextBox => (PropertyEditorKind.ShortText, true, null),
            Constants.PropertyEditors.Aliases.EmailAddress => (PropertyEditorKind.ShortText, true, null),
            Constants.PropertyEditors.Aliases.TextArea => (PropertyEditorKind.LongText, true, null),
            Constants.PropertyEditors.Aliases.MarkdownEditor => (PropertyEditorKind.LongText, true, null),
            Constants.PropertyEditors.Aliases.RichText => (PropertyEditorKind.RichText, true, null),
            Constants.PropertyEditors.Aliases.Integer => (PropertyEditorKind.Numeric, true, null),
            Constants.PropertyEditors.Aliases.Decimal => (PropertyEditorKind.Numeric, true, null),
            Constants.PropertyEditors.Aliases.Slider => (PropertyEditorKind.Numeric, true, null),
            Constants.PropertyEditors.Aliases.Boolean => (PropertyEditorKind.Boolean, true, null),
            Constants.PropertyEditors.Aliases.DateTime => (PropertyEditorKind.DateTime, true, null),
            Constants.PropertyEditors.Aliases.DropDownListFlexible => (PropertyEditorKind.Dropdown, true, null),
            Constants.PropertyEditors.Aliases.RadioButtonList => (PropertyEditorKind.Dropdown, true, null),
            Constants.PropertyEditors.Aliases.CheckBoxList => (PropertyEditorKind.CheckboxList, true, null),
            Constants.PropertyEditors.Aliases.ContentPicker => (PropertyEditorKind.ContentPicker, true, null),
            Constants.PropertyEditors.Aliases.MultiNodeTreePicker => (PropertyEditorKind.ContentPicker, true, null),
            Constants.PropertyEditors.Aliases.MediaPicker3 => (PropertyEditorKind.MediaPicker, true, null),
            Constants.PropertyEditors.Aliases.MultipleMediaPicker => (PropertyEditorKind.MediaPicker, true, null),
            Constants.PropertyEditors.Aliases.MultiUrlPicker => (PropertyEditorKind.MultiUrlPicker, true, null),
            Constants.PropertyEditors.Aliases.BlockGrid => (PropertyEditorKind.BlockGrid, true, null),
            Constants.PropertyEditors.Aliases.BlockList => (PropertyEditorKind.BlockList, true, null),
            _ when alias.StartsWith("Umbraco.", StringComparison.Ordinal)
                => (PropertyEditorKind.Unsupported, false,
                    $"Content Studio does not write to the built-in editor '{alias}' yet."),
            _ => (PropertyEditorKind.Unknown, false,
                $"Custom or third-party editor '{alias}' is not supported; serialization will not be guessed."),
        };
    }

    private static PropertyEditorConstraints? ReadConstraints(object? configurationObject)
    {
        // Only typed configurations that exist on both Umbraco 17 and 18 compile targets.
        return configurationObject switch
        {
            DropDownFlexibleConfiguration dropdown => new PropertyEditorConstraints
            {
                Multiple = dropdown.Multiple,
                AllowedValues = dropdown.Items?
                    .Where(i => !string.IsNullOrWhiteSpace(i))
                    .ToArray(),
            },
            BlockListConfiguration blockList => new PropertyEditorConstraints
            {
                Min = blockList.ValidationLimit?.Min,
                Max = blockList.ValidationLimit?.Max,
            },
            BlockGridConfiguration blockGrid => new PropertyEditorConstraints
            {
                Min = blockGrid.ValidationLimit?.Min,
                Max = blockGrid.ValidationLimit?.Max,
            },
            MultiNodePickerConfiguration picker => new PropertyEditorConstraints
            {
                Min = picker.MinNumber,
                Max = picker.MaxNumber,
                PicksPages = picker.TreeSource?.ObjectType is null or "content",
            },
            _ => new PropertyEditorConstraints(),
        };
    }
}
