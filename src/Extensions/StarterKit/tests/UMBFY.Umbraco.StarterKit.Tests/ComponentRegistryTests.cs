using UMBFY.Umbraco.StarterKit.Components;
using Xunit;

namespace UMBFY.Umbraco.StarterKit.Tests;

public sealed class ComponentRegistryTests
{
    [Fact]
    public void Registry_RegistersTextSectionComponent()
    {
        ComponentRegistry registry = new();
        registry.Register(TextSectionComponent.Instance);

        IComponentDescriptor component = registry.GetRequired(StarterKitConstants.TextSectionComponentId);
        Assert.Equal("Text Section", component.Name);
        Assert.Equal(ComponentCategory.ContentAndText.Id, component.Category);
        Assert.Equal(RenderingStrategy.RazorPartial, component.RenderingStrategy);
        Assert.Equal(6, component.SupportedVariants.Count); // 0.94: + Reading Width, Heading Beside, Two Columns, Highlight Box
        Assert.Contains(component.SupportedVariants, variant => variant.Id == "default");
        Assert.Contains(component.SupportedVariants, variant => variant.Id == "centered");
        Assert.True(component.Capabilities.HasFlag(ComponentCapability.SupportsVariants));
        Assert.Equal("umbfyTextSection", component.ContentElementAlias);
        Assert.Equal("umbfyTextSectionSettings", component.SettingsElementAlias);
    }

    [Fact]
    public void Registry_RejectsDuplicateComponentIds()
    {
        ComponentRegistry registry = new();
        registry.Register(TextSectionComponent.Instance);

        InvalidOperationException ex = Assert.Throws<InvalidOperationException>(
            () => registry.Register(TextSectionComponent.Instance));

        Assert.Contains("already registered", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Registry_UnknownComponentLookupThrows()
    {
        ComponentRegistry registry = new();
        Assert.False(registry.TryGet("umbfy.component.missing", out _));
        Assert.Throws<KeyNotFoundException>(() => registry.GetRequired("umbfy.component.missing"));
    }

    [Fact]
    public void TextSection_ExposesAppearanceAndContentSchemaReferences()
    {
        TextSectionComponent component = TextSectionComponent.Instance;
        Assert.Equal("umbfy.content.text-section/1", component.ContentSchemaReference);
        Assert.Equal("umbfy.appearance.component/1", component.AppearanceSettingsSchemaReference);
        Assert.False(string.IsNullOrWhiteSpace(component.DefaultAppearance.PaddingTokenId));
    }
}
