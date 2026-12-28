using Umbraco.Cms.Core;
using UMBFY.Umbraco.ContentStudio.Discovery;
using UMBFY.Umbraco.ContentStudio.Discovery.Models;
using Xunit;

namespace UMBFY.Umbraco.ContentStudio.Tests;

public sealed class PropertyEditorCapabilityClassifierTests
{
    private readonly PropertyEditorCapabilityClassifier _classifier = new();

    [Theory]
    [InlineData(Constants.PropertyEditors.Aliases.TextBox, PropertyEditorKind.ShortText)]
    [InlineData(Constants.PropertyEditors.Aliases.TextArea, PropertyEditorKind.LongText)]
    [InlineData(Constants.PropertyEditors.Aliases.RichText, PropertyEditorKind.RichText)]
    [InlineData(Constants.PropertyEditors.Aliases.Integer, PropertyEditorKind.Numeric)]
    [InlineData(Constants.PropertyEditors.Aliases.Boolean, PropertyEditorKind.Boolean)]
    [InlineData(Constants.PropertyEditors.Aliases.DateTime, PropertyEditorKind.DateTime)]
    [InlineData(Constants.PropertyEditors.Aliases.DropDownListFlexible, PropertyEditorKind.Dropdown)]
    [InlineData(Constants.PropertyEditors.Aliases.CheckBoxList, PropertyEditorKind.CheckboxList)]
    [InlineData(Constants.PropertyEditors.Aliases.ContentPicker, PropertyEditorKind.ContentPicker)]
    [InlineData(Constants.PropertyEditors.Aliases.MediaPicker3, PropertyEditorKind.MediaPicker)]
    [InlineData(Constants.PropertyEditors.Aliases.MultiUrlPicker, PropertyEditorKind.MultiUrlPicker)]
    [InlineData(Constants.PropertyEditors.Aliases.BlockGrid, PropertyEditorKind.BlockGrid)]
    [InlineData(Constants.PropertyEditors.Aliases.BlockList, PropertyEditorKind.BlockList)]
    public void KnownEditors_AreSupported(string alias, string kind)
    {
        (string mapped, bool supported, string? reason) = PropertyEditorCapabilityClassifier.Map(alias);

        Assert.Equal(kind, mapped);
        Assert.True(supported);
        Assert.Null(reason);
    }

    [Fact]
    public void UnknownCustomEditor_IsUnsupportedWithoutGuessing()
    {
        PropertyCapability capability = _classifier.Classify(
            "widget",
            "Widget",
            Guid.NewGuid(),
            "My.Vendor.Widget",
            mandatory: false,
            validationRegExp: null,
            variations: "Nothing",
            configurationObject: null);

        Assert.False(capability.Supported);
        Assert.Equal(PropertyEditorKind.Unknown, capability.Kind);
        Assert.Contains("not be guessed", capability.UnsupportedReason, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void UnlistedBuiltInEditor_IsUnsupported()
    {
        (string kind, bool supported, string? reason) =
            PropertyEditorCapabilityClassifier.Map(Constants.PropertyEditors.Aliases.ColorPicker);

        Assert.Equal(PropertyEditorKind.Unsupported, kind);
        Assert.False(supported);
        Assert.Contains("does not write to the built-in editor", reason, StringComparison.OrdinalIgnoreCase);
    }
}
