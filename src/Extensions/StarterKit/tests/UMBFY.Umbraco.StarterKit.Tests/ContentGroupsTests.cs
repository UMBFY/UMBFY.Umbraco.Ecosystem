using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Strings;
using UMBFY.Umbraco.StarterKit.Components.Schema;
using Xunit;

namespace UMBFY.Umbraco.StarterKit.Tests;

/// <summary>
/// 0.105: a section's Content tab reads Intro (switch, heading, text), Content, Outro; the intro's text comes from
/// a shared composition; fields of a site's own tabs are left alone.
/// </summary>
public sealed class ContentGroupsTests
{
    private static readonly IShortStringHelper Strings = new DefaultShortStringHelper(new DefaultShortStringHelperConfig());

    private static ContentType Section(params (string Alias, string Tab)[] fields)
    {
        var type = new ContentType(Strings, -1) { Alias = "umbfyFeatureGrid" };
        foreach ((string alias, string tab) in fields)
        {
            type.AddPropertyType(new PropertyType(Strings, "Umbraco.TextBox", ValueStorageType.Nvarchar, alias) { Name = alias }, tab, tab);
        }

        foreach (PropertyGroup group in type.PropertyGroups)
        {
            group.Type = PropertyGroupType.Tab;
        }

        return type;
    }

    private static string[] Group(IContentType type, string alias) =>
        type.PropertyGroups.First(g => g.Alias == alias).PropertyTypes!.OrderBy(p => p.SortOrder).Select(p => p.Alias).ToArray();

    [Fact]
    public void An_upgraded_section_has_its_content_fields_in_intro_content_and_outro_groups_with_nothing_removed()
    {
        ContentType type = Section(
            ("description", "content"),
            ("introduction", "content"),
            ("columns", "content"),
            (ComponentSchemaAliases.OutroHeadingAlias, "content"),
            ("seoNote", "siteTab"));

        Assert.True(StarterKitComponentSchemaInstaller.ArrangeContentGroups(type));

        Assert.Equal(5, type.PropertyTypes.Count());
        Assert.Equal(["description", "introduction"], Group(type, "content/intro"));
        Assert.Equal(["columns"], Group(type, "content/main"));
        Assert.Equal([ComponentSchemaAliases.OutroHeadingAlias], Group(type, "content/outro"));
        Assert.Empty(type.PropertyGroups.First(g => g.Alias == "content").PropertyTypes!);

        // A site's own tab is not the package's to arrange.
        Assert.Equal(["seoNote"], Group(type, "siteTab"));

        PropertyGroup[] groups = type.PropertyGroups.Where(g => g.Alias!.StartsWith("content/", StringComparison.Ordinal)).OrderBy(g => g.SortOrder).ToArray();
        Assert.Equal(["Intro", "Content", "Outro"], groups.Select(g => g.Name));
        Assert.All(groups, g => Assert.Equal(PropertyGroupType.Group, g.Type));

        // Idempotent: the second start changes nothing.
        Assert.False(StarterKitComponentSchemaInstaller.ArrangeContentGroups(type));
    }

    [Fact]
    public void A_group_with_none_of_the_types_fields_is_not_created()
    {
        ContentType type = Section(("columns", "content"));

        Assert.True(StarterKitComponentSchemaInstaller.ArrangeContentGroups(type));

        Assert.Contains(type.PropertyGroups, g => g.Alias == "content/main");
        Assert.DoesNotContain(type.PropertyGroups, g => g.Alias is "content/intro" or "content/outro");
    }

    [Fact]
    public void The_intro_and_outro_fields_are_named_and_every_composition_that_adds_content_is_arranged()
    {
        Assert.Equal("content/intro", StarterKitComponentSchemaInstaller.ContentGroupOf[ComponentSchemaAliases.ShowIntroAlias].Group);
        Assert.Equal("content/intro", StarterKitComponentSchemaInstaller.ContentGroupOf["heading"].Group);
        Assert.Equal("content/intro", StarterKitComponentSchemaInstaller.ContentGroupOf["description"].Group);
        Assert.Equal("content/outro", StarterKitComponentSchemaInstaller.ContentGroupOf[ComponentSchemaAliases.OutroButtonsAlias].Group);

        Assert.Contains(ComponentSchemaAliases.BlockIntroTextCompositionKey, StarterKitComponentSchemaInstaller.ContentGroupCompositions);
        Assert.Contains(ComponentSchemaAliases.BlockOutroCompositionKey, StarterKitComponentSchemaInstaller.ContentGroupCompositions);

        // A fixed key of its own, never one already shipped.
        Assert.Equal(Guid.Parse("a1000001-0007-4000-8000-000000000053"), ComponentSchemaAliases.BlockIntroTextCompositionKey);
        Assert.Equal("umbfyBlockIntroText", ComponentSchemaAliases.BlockIntroTextComposition);
    }
}
