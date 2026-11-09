using System.Text.Json;
using UMBFY.Umbraco.StarterKit.Components;
using UMBFY.Umbraco.StarterKit.Core;
using UMBFY.Umbraco.StarterKit.PropertyEditors;
using Xunit;
using Rendering = UMBFY.Umbraco.StarterKit.Components.Rendering;

namespace UMBFY.Umbraco.StarterKit.Tests;

/// <summary>0.87: heading alignment (Follow section vs explicit Left / Centre / Right) and Width &amp; Alignment ids.</summary>
public sealed class Sk087EditorsTests
{
    private static HeadingValue Read(object value) =>
        HeadingValue.Read(Fake.Element("hero", ("heading", JsonSerializer.Serialize(value))), "heading");

    [Fact]
    public void ValuesSavedBefore087_KeepTheirAlignment()
    {
        // No "align": "start" follows the section (as before), centre / end are fixed.
        HeadingValue legacyStart = Read(new { text = "A", eyebrowAlign = "start" });
        Assert.Null(legacyStart.Align);
        Assert.True(legacyStart.FollowsSection);
        Assert.Equal("center", Rendering.HeadingMarkup.FollowSection(legacyStart, "center").EyebrowAlign);

        HeadingValue legacyEnd = Read(new { text = "A", eyebrowAlign = "end" });
        Assert.False(legacyEnd.FollowsSection);
        Assert.Equal("end", Rendering.HeadingMarkup.FollowSection(legacyEnd, "center").EyebrowAlign);
    }

    [Fact]
    public void FollowSection_TakesTheSectionAlignment()
    {
        HeadingValue auto = Read(new { text = "A", align = "auto", eyebrowAlign = "start" });
        Assert.Equal("auto", auto.Align);
        Assert.Equal("start", auto.EyebrowAlign);
        Assert.True(auto.FollowsSection);
        Assert.Equal("center", Rendering.HeadingMarkup.FollowSection(auto, "center").EyebrowAlign);
        Assert.Equal("end", Rendering.HeadingMarkup.FollowSection(auto, "end").EyebrowAlign);
        Assert.Equal("start", Rendering.HeadingMarkup.FollowSection(auto, null).EyebrowAlign);
        Assert.False(auto.HasChrome);
    }

    [Fact]
    public void ExplicitLeft_StaysLeftInACentredSection()
    {
        HeadingValue left = Read(new { text = "A", align = "start", eyebrowAlign = "start" });
        Assert.False(left.FollowsSection);
        HeadingValue placed = Rendering.HeadingMarkup.FollowSection(left, "center");
        Assert.Equal("start", placed.EyebrowAlign);
        Assert.Contains("umbfy-heading--align-start", Rendering.HeadingMarkup.RenderChrome(placed));

        // Form-style blocks render the chrome (and so the explicit alignment) instead of a bare heading.
        Assert.True(left.HasChrome);
        Assert.Contains("umbfy-heading--align-start", Rendering.HeadingMarkup.RenderBlockHeading(left, null, "umbfy-form__title"));
    }

    [Fact]
    public void Align_WinsOverTheMirroredEyebrowAlign_AndUnknownValuesFollowTheSection()
    {
        // The editor mirrors align into eyebrowAlign; align is what counts.
        HeadingValue centre = Read(new { text = "A", align = "center", eyebrowAlign = "start" });
        Assert.Equal("center", centre.EyebrowAlign);
        Assert.Contains("umbfy-heading--align-center", Rendering.HeadingMarkup.RenderChrome(centre));

        HeadingValue junk = Read(new { text = "A", align = "justify", eyebrowAlign = "end" });
        Assert.Equal("auto", junk.Align);
        Assert.Equal("start", junk.EyebrowAlign);
        Assert.True(junk.FollowsSection);
    }

    [Theory]
    [InlineData("narrow")]
    [InlineData("default")]
    [InlineData("standard")]
    [InlineData("wide")]
    [InlineData("extra-wide")]
    [InlineData("full")]
    public void Validator_AcceptsEveryWidthTheEditorWrites(string width)
    {
        PropertyEditorValidationResult result = new PropertyEditorValueValidator().ValidateLayout(
            new LayoutStyleValue(StarterKitSchemaVersions.PropertyEditorValue, StyleValueMode.Preset, ContainerWidth: width));
        Assert.True(result.IsValid, string.Join("; ", result.Errors));
    }

    [Fact]
    public void Validator_StillRejectsUnknownWidths()
    {
        PropertyEditorValidationResult result = new PropertyEditorValueValidator().ValidateLayout(
            new LayoutStyleValue(StarterKitSchemaVersions.PropertyEditorValue, StyleValueMode.Preset, ContainerWidth: "huge"));
        Assert.False(result.IsValid);
    }
}
