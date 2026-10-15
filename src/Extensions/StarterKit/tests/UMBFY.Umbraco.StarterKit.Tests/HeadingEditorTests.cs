using System.Reflection;
using System.Text.Json;
using UMBFY.Umbraco.StarterKit.Components;
using UMBFY.Umbraco.StarterKit.Components.Schema;
using UMBFY.Umbraco.StarterKit.Core;
using Xunit;

namespace UMBFY.Umbraco.StarterKit.Tests;

/// <summary>SK-08.14/15: Heading editor value shape and Content-tab adoption lists.</summary>
public sealed class HeadingEditorTests
{
    [Fact]
    public void HeadingValue_NormalizesJson_AndKeepsLegacyPlainText()
    {
        string json = JsonSerializer.Serialize(new
        {
            schemaVersion = StarterKitSchemaVersions.PropertyEditorValue,
            text = "  Hello  ",
            element = "H3",
        });

        HeadingValue fromJson = HeadingValue.Read(Fake.Element("hero", ("heading", json)), "heading");
        Assert.Equal("Hello", fromJson.Text);
        Assert.Equal("h3", fromJson.Element);
        Assert.Equal(3, fromJson.Level);

        HeadingValue fromPlain = HeadingValue.Read(
            Fake.Element("hero", ("heading", "Plain title"), ("headingLevel", "1")),
            "heading",
            "headingLevel");
        Assert.Equal("Plain title", fromPlain.Text);
        Assert.Equal("h1", fromPlain.Element);
    }

    [Fact]
    public void Schema_AdoptsHeadingEditorAndContentButtons_OnConstantTab()
    {
        Assert.Equal("starter-kit-component-schema-v8", ComponentSchemaAliases.SchemaInstallerVersion);

        Type installer = typeof(StarterKitComponentSchemaInstaller);
        FieldInfo headings = installer.GetField("HeadingEditorElements", BindingFlags.NonPublic | BindingFlags.Static)!;
        FieldInfo buttons = installer.GetField("ButtonContentElements", BindingFlags.NonPublic | BindingFlags.Static)!;
        FieldInfo layouts = installer.GetField("ContentTabLayouts", BindingFlags.NonPublic | BindingFlags.Static)!;

        Guid[] headingKeys = (Guid[])headings.GetValue(null)!;
        Guid[] buttonKeys = (Guid[])buttons.GetValue(null)!;
        (Guid Element, string[] ContentOrder)[] tabs = ((Guid Element, string[] ContentOrder)[])layouts.GetValue(null)!;

        Assert.Contains(ComponentSchemaAliases.HeroContentKey, headingKeys);
        Assert.Contains(ComponentSchemaAliases.CtaBannerContentKey, headingKeys);
        Assert.Contains(ComponentSchemaAliases.TeamContentKey, headingKeys);
        Assert.Contains(ComponentSchemaAliases.FeatureGridContentKey, buttonKeys);
        Assert.Contains(ComponentSchemaAliases.TextSectionContentKey, buttonKeys);

        (Guid Element, string[] ContentOrder) cta = Assert.Single(tabs, t => t.Element == ComponentSchemaAliases.CtaBannerContentKey);
        Assert.Equal(["eyebrow", "heading", "description", "media", "buttons"], cta.ContentOrder);
        Assert.True(Array.IndexOf(cta.ContentOrder, "heading") < Array.IndexOf(cta.ContentOrder, "buttons"));
    }
}
