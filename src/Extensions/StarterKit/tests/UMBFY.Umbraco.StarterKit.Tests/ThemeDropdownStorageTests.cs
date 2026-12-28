using System.Reflection;
using System.Text.Json.Nodes;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using UMBFY.Umbraco.StarterKit.Api;
using UMBFY.Umbraco.StarterKit.Composers;
using UMBFY.Umbraco.StarterKit.Core;
using UMBFY.Umbraco.StarterKit.PropertyEditors;
using UMBFY.Umbraco.StarterKit.SiteBuilder;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Themes;
using UMBFY.Umbraco.StarterKit.StarterSites;
using UMBFY.Umbraco.StarterKit.ThemeEngine;
using UMBFY.Umbraco.StarterKit.ThemeEngine.Designer;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Events;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Notifications;
using Umbraco.Cms.Core.Services;
using Umbraco.Cms.Core.Strings;
using Umbraco.Cms.Core.Sync;
using Xunit;

namespace UMBFY.Umbraco.StarterKit.Tests;

/// <summary>
/// The backoffice keeps a dropdown's pick only when it is stored as an array (<c>["rounded"]</c>); bare text is
/// dropped by the next save of the theme. Everything that writes a theme has to write the array, themes that hold
/// bare text are repaired, and reading accepts both.
/// </summary>
public sealed class ThemeDropdownStorageTests
{
    private static readonly IShortStringHelper Strings = new DefaultShortStringHelper(new DefaultShortStringHelperConfig());

    private static readonly NativeThemeProperty[] Dropdowns =
        [.. NativeThemeProperties.All.Where(p => p.Kind == NativeThemeValueKind.Choice)];

    [Fact]
    public void A_new_website_stores_every_dropdown_as_an_array()
    {
        IContent theme = Theme();

        StarterSiteImporter.SeedThemeDesign(theme, Preset(BrandThemeIds.Harbor).Recipe.Normalize());

        Assert.Equal("""["rounded"]""", theme.GetValue<string>("shapeCorners"));
        Assert.Equal("""["pill"]""", theme.GetValue<string>("shapeButtons"));
        Assert.Equal("""["compact"]""", theme.GetValue<string>("typeScale"));
        Assert.Equal("#0F766E", theme.GetValue<string>("colorPrimary"));
        Assert.Equal("system:humanist", theme.GetValue<string>("fontBodyId"));
        AssertNoBareDropdown(theme);
    }

    [Fact]
    public void Every_preset_offers_its_dropdown_values_as_arrays_and_the_rest_as_text()
    {
        foreach (ThemeRecipePreset preset in ThemeRecipePresets.All)
        {
            ThemeDesignerPreset described = StarterKitThemeDesignerController.Describe(preset);
            foreach ((string alias, object? value) in described.Values.Where(v => v.Value is not null))
            {
                bool dropdown = Dropdowns.Any(p => p.Alias == alias);
                Assert.True(dropdown ? value is string[] { Length: 1 } : value is string, $"{preset.Id}.{alias}: {value}");
            }
        }

        IReadOnlyDictionary<string, object?> harbor = StarterKitThemeDesignerController.Describe(Preset(BrandThemeIds.Harbor)).Values;
        Assert.Equal(["rounded"], Assert.IsType<string[]>(harbor["shapeCorners"]));
    }

    [Fact]
    public void A_preset_clears_what_another_preset_sets_and_leaves_an_editors_own_fields_alone()
    {
        IReadOnlyDictionary<string, object?> studio = StarterKitThemeDesignerController.Describe(Preset(BrandThemeIds.Studio)).Values;

        // Around SaaS sets these; Studio does not.
        foreach (string alias in new[] { "spacingSection", "motionSpeed", "shapeCardShadow", "layoutHeadingAlign" })
        {
            Assert.True(studio.TryGetValue(alias, out object? value), alias);
            Assert.Null(value);
        }

        // No preset sets these, so a value in one is the editor's own.
        foreach (string alias in new[] { "customCss", "customJs", "logoSize", "logoHeight", "colorHeading", "shapeCards" })
        {
            Assert.DoesNotContain(alias, studio.Keys);
        }
    }

    [Fact]
    public void Picking_any_preset_after_any_other_gives_the_same_theme_as_picking_it_first()
    {
        foreach (ThemeRecipePreset second in ThemeRecipePresets.All)
        {
            string expected = Pick(new ThemeRecipe(), second).ToJson();
            foreach (ThemeRecipePreset first in ThemeRecipePresets.All)
            {
                Assert.Equal(expected, Pick(Pick(new ThemeRecipe(), first), second).ToJson());
            }
        }

        static ThemeRecipe Pick(ThemeRecipe theme, ThemeRecipePreset preset)
        {
            Dictionary<string, string?> values = new(ThemeRecipeProjection.Flatten(theme), StringComparer.Ordinal);
            foreach ((string alias, object? value) in StarterKitThemeDesignerController.Describe(preset).Values)
            {
                values[alias] = value is string[] pick ? $"[\"{pick[0]}\"]" : (string?)value;
            }

            values["basedOn"] = preset.Id;
            return ThemeRecipeProjection.Project(values, theme);
        }
    }

    [Fact]
    public void Both_stored_forms_of_every_dropdown_give_the_same_theme()
    {
        foreach (NativeThemeProperty property in Dropdowns)
        {
            // A section colour takes any theme colour; its data type lists the schemes.
            foreach (string value in property.Allowed)
            {
                string bare = Project(value);
                Assert.Equal(bare, Project($"[\"{value}\"]"));

                string Project(string stored) => ThemeRecipeProjection
                    .Project(new Dictionary<string, string?> { ["colorPrimary"] = "#112233", [property.Alias] = stored }, null)
                    .ToJson();
            }
        }
    }

    [Fact]
    public void The_upgrade_fills_dropdowns_as_arrays()
    {
        IReadOnlyDictionary<string, string?> writes = NativeThemeBackfill.Plan(
            Preset(BrandThemeIds.Harbor).Recipe, _ => null, _ => true);

        Assert.Equal("""["rounded"]""", writes["shapeCorners"]);
        Assert.Equal("#0F766E", writes["colorPrimary"]);
        Assert.All(writes.Where(w => Dropdowns.Any(p => p.Alias == w.Key)), w => Assert.StartsWith("[", w.Value));
    }

    [Fact]
    public void The_repair_rewrites_bare_values_and_keeps_empty_fields_empty()
    {
        IContent theme = Theme();
        theme.SetValue("shapeCorners", "rounded");
        theme.SetValue("sectionBaseScheme", "neutral-dark");
        theme.SetValue("shapeButtons", """["pill"]""");
        theme.SetValue("colorPrimary", "#112233");
        theme.SetValue("customCss", "[data-x]{color:red}");
        (NativeThemeBackfill repair, List<string> calls) = Repair(theme);

        Assert.Equal(1, repair.RepairDropdowns().ThemesUpdated);

        Assert.Equal("""["rounded"]""", theme.GetValue<string>("shapeCorners"));
        Assert.Equal("""["neutral-dark"]""", theme.GetValue<string>("sectionBaseScheme"));
        Assert.Equal("""["pill"]""", theme.GetValue<string>("shapeButtons"));
        Assert.Equal("#112233", theme.GetValue<string>("colorPrimary"));
        Assert.Equal("[data-x]{color:red}", theme.GetValue<string>("customCss"));
        Assert.Null(theme.GetValue<string>("typeScale"));
        Assert.Equal(["Save"], calls);

        // Nothing left to do: a second run does not touch the theme.
        Assert.Equal(0, repair.RepairDropdowns().ThemesUpdated);
        Assert.Equal(["Save"], calls);
    }

    [Theory]
    [InlineData(true, false, "Save,Publish")]
    [InlineData(true, true, "Save")]
    [InlineData(false, true, "Save")]
    public void The_repair_publishes_only_a_theme_without_unpublished_changes(bool published, bool edited, string expected)
    {
        IContent theme = Theme();
        theme.SetValue("shapeCorners", "rounded");
        typeof(Content).GetProperty("Published")!.SetValue(theme, published);
        typeof(Content).GetProperty("Edited")!.SetValue(theme, edited);
        (NativeThemeBackfill repair, List<string> calls) = Repair(theme);

        repair.RepairDropdowns();

        Assert.Equal(expected, string.Join(",", calls));
    }

    [Fact]
    public void A_theme_that_could_not_be_saved_is_reported_so_the_repair_runs_again()
    {
        IContent theme = Theme();
        theme.SetValue("shapeCorners", "rounded");
        (NativeThemeBackfill repair, _) = Repair(theme, saves: false);

        NativeThemeBackfillResult result = repair.RepairDropdowns();

        Assert.Equal(0, result.ThemesUpdated);
        Assert.Contains("could not", Assert.Single(result.Messages), StringComparison.Ordinal);
    }

    [Fact]
    public void A_field_a_site_moved_to_a_text_box_keeps_its_text()
    {
        IContent theme = Theme(dropdownEditor: Constants.PropertyEditors.Aliases.TextBox);
        theme.SetValue("shapeCorners", "rounded");

        Assert.False(ThemeChoiceValues.Normalize(theme, _ => null));
        Assert.Equal("rounded", theme.GetValue<string>("shapeCorners"));
    }

    [Fact]
    public void Named_styles_get_their_dropdowns_repaired_inside_the_collection()
    {
        ThemeRecipe recipe = new ThemeRecipe
        {
            Buttons = new RecipeButtons
            {
                NextId = 2,
                Styles = [new RecipeButtonStyle { Id = StyleRegistry.ButtonId(1), Name = "Call to action", Base = "solid", Scheme = "accent", Shape = "pill" }],
            },
        }.Normalize();
        IContent theme = Theme();
        theme.SetValue("colorPrimary", "#112233");
        theme.SetValue(SiteBuilderAliases.ThemeButtonStyles, NativeStyleCollections.Buttons(recipe.Buttons));
        (NativeThemeBackfill repair, _) = Repair(theme);

        repair.RepairDropdowns();

        string stored = theme.GetValue<string>(SiteBuilderAliases.ThemeButtonStyles)!;
        Dictionary<string, string?> fields = JsonNode.Parse(stored)!["contentData"]![0]!["values"]!.AsArray()
            .ToDictionary(v => (string)v!["alias"]!, v => (string?)v!["value"]);
        Assert.Equal("""["pill"]""", fields[SiteBuilderAliases.ButtonStyleShape]);
        Assert.Equal("Call to action", fields[SiteBuilderAliases.ButtonStyleName]);

        RecipeButtonStyle style = Assert.Single(
            ThemeRecipeProjection.Project(new Dictionary<string, string?> { [SiteBuilderAliases.ThemeButtonStyles] = stored }, null).Buttons!.Styles!,
            s => s.Id == StyleRegistry.ButtonId(1));
        Assert.Equal(("solid", "accent", "pill"), (style.Base, style.Scheme, style.Shape));
    }

    [Fact]
    public void Saving_a_theme_from_code_stores_its_dropdowns_as_arrays()
    {
        IContent theme = Theme();
        theme.SetValue("shapeCorners", "rounded");
        var handler = new ThemeNotificationHandler(
            Fake<IContentService>((_, _) => null),
            Fake<IContentTypeService>((_, _) => null),
            new FakeMediaResolver(),
            null!,
            null!,
            NullLogger<ThemeNotificationHandler>.Instance);

        handler.Handle(new ContentSavingNotification(theme, new EventMessages()));

        Assert.Equal("""["rounded"]""", theme.GetValue<string>("shapeCorners"));
        Assert.Equal("rounded", ThemeRecipe.Parse(theme.GetValue<string>(SiteBuilderAliases.ThemeDesign))!.Shape!.Corners);
    }

    [Fact]
    public async Task An_up_to_date_site_runs_only_the_repair_once_and_retries_a_failed_one()
    {
        // Every step of 1.0.0-rc.2 is done; only the repair is new.
        var options = new StarterKitOptions();
        Dictionary<string, string?> store = new(StringComparer.Ordinal)
        {
            [StarterKitSchemaStartupHandler.SchemaStampKey] = StarterKitSchemaStartupHandler.CurrentStamp(options, []),
            [StarterKitSchemaStartupHandler.WebsiteSettingsStampKey] = StarterKitSchemaStartupHandler.WebsiteSettingsComplete,
            [StarterKitSchemaStartupHandler.ConfigurationFoldersStampKey] = StarterKitSchemaStartupHandler.ConfigurationFoldersComplete,
            [StarterKitSchemaStartupHandler.HeaderFooterNodesStampKey] = StarterKitSchemaStartupHandler.HeaderFooterNodesComplete,
            [StarterKitSchemaStartupHandler.GlobalDefaultsRemovedStampKey] = StarterKitSchemaStartupHandler.GlobalDefaultsRemovedComplete,
            [StarterKitSchemaStartupHandler.CountdownDatesStampKey] = StarterKitSchemaStartupHandler.CountdownDatesComplete,
            [StarterKitSchemaStartupHandler.LegacyEyebrowsStampKey] = StarterKitSchemaStartupHandler.LegacyEyebrowsComplete,
            [StarterKitSchemaStartupHandler.NativeThemeStampKey] = StarterKitSchemaStartupHandler.NativeThemeComplete,
        };
        var themes = new FakeBackfill { Result = new NativeThemeBackfillResult(0, ["\"T\" could not be repaired: locked"]) };
        var upgrader = new StarterKitSchemaUpgrader(
            Options.Create(options),
            Fake<IRuntimeState>((method, _) => method.Name == "get_Level" ? RuntimeLevel.Run : null),
            Fake<IServerRoleAccessor>((_, _) => ServerRole.Single),
            Fake<IKeyValueService>((method, args) => method.Name switch
            {
                "GetValue" => store.GetValueOrDefault((string)args![0]!),
                "SetValue" => store[(string)args![0]!] = (string)args[1]!,
                _ => null,
            }),
            null!, null!, null!, null!, null!, null!, themes, [], null!, NullLogger<StarterKitSchemaUpgrader>.Instance);

        Assert.True(upgrader.IsPending());
        await upgrader.RunAsync(force: false);
        Assert.True(upgrader.IsPending());

        themes.Result = new NativeThemeBackfillResult(1, ["Dropdown values of 1 theme(s) stored."]);
        SchemaUpgradeRun run = await upgrader.RunAsync(force: false);
        Assert.True(run.Success);
        Assert.Equal(1, run.Changes);
        Assert.False(upgrader.IsPending());

        // The fill of empty fields did not run again: it would write into fields an editor left empty.
        Assert.Equal((0, 2), (themes.Fills, themes.Repairs));
    }

    private sealed class FakeBackfill : INativeThemeBackfill
    {
        public NativeThemeBackfillResult Result { get; set; } = new(0, []);

        public int Fills { get; private set; }

        public int Repairs { get; private set; }

        public NativeThemeBackfillResult Run()
        {
            Fills++;
            return Result;
        }

        public NativeThemeBackfillResult RepairDropdowns()
        {
            Repairs++;
            return Result;
        }
    }

    private static ThemeRecipePreset Preset(string id) => ThemeRecipePresets.Find(id)!;

    private static void AssertNoBareDropdown(IContent theme) => Assert.All(
        Dropdowns,
        p => Assert.True(theme.GetValue<string>(p.Alias) is null or ['[', ..], $"{p.Alias}: {theme.GetValue<string>(p.Alias)}"));

    /// <summary>A theme node with every native property on the editor the installer gives it.</summary>
    private static Content Theme(string dropdownEditor = Constants.PropertyEditors.Aliases.DropDownListFlexible)
    {
        var type = new ContentType(Strings, -1) { Alias = SiteBuilderAliases.ThemeDocumentType };
        foreach (NativeThemeProperty property in NativeThemeProperties.All)
        {
            Add(type, property.Alias, property.Kind switch
            {
                NativeThemeValueKind.Choice when property.Alias == "sectionBaseScheme" => SectionSurfaceColourEditor.EditorAlias,
                NativeThemeValueKind.Choice => dropdownEditor,
                NativeThemeValueKind.Collection => Constants.PropertyEditors.Aliases.BlockList,
                _ => Constants.PropertyEditors.Aliases.TextBox,
            });
        }

        Add(type, SiteBuilderAliases.ThemeDesign, Constants.PropertyEditors.Aliases.TextArea);
        return new Content("Theme", -1, type);
    }

    private static void Add(ContentType type, string alias, string editor) =>
        type.AddPropertyType(new PropertyType(Strings, editor, ValueStorageType.Ntext, alias) { Name = alias });

    private static (NativeThemeBackfill Repair, List<string> Calls) Repair(IContent theme, bool saves = true)
    {
        var button = new ContentType(Strings, -1) { Alias = SiteBuilderAliases.ThemeButtonStyle };
        Add(button, SiteBuilderAliases.ButtonStyleName, Constants.PropertyEditors.Aliases.TextBox);
        foreach (string alias in new[] { SiteBuilderAliases.ButtonStyleBase, SiteBuilderAliases.ButtonStyleScheme, SiteBuilderAliases.ButtonStyleShape })
        {
            Add(button, alias, Constants.PropertyEditors.Aliases.DropDownListFlexible);
        }

        List<string> calls = [];
        IContentTypeService types = Fake<IContentTypeService>((method, args) => method.Name == "Get" && args![0] is Guid key
            ? key == SiteBuilderAliases.ThemeButtonStyleKey ? button
                : key == SiteBuilderAliases.ThemeDocumentTypeKey ? ThemeType(theme) : null
            : null);
        IContentService content = Fake<IContentService>((method, args) =>
        {
            switch (method.Name)
            {
                case "GetPagedOfType":
                    args![Array.FindIndex(method.GetParameters(), p => p.IsOut)] = 1L;
                    return new[] { theme };
                case "Save":
                    calls.Add("Save");
                    return saves ? OperationResult.Succeed(new EventMessages()) : OperationResult.Cancel(new EventMessages());
                case "Publish":
                    calls.Add("Publish");
                    return new PublishResult(new EventMessages(), theme);
                default:
                    return null;
            }
        });
        return (new NativeThemeBackfill(content, types, NullLogger<NativeThemeBackfill>.Instance), calls);
    }

    private static ContentType ThemeType(IContent theme)
    {
        var type = new ContentType(Strings, -1) { Alias = SiteBuilderAliases.ThemeDocumentType };
        foreach (IProperty property in theme.Properties)
        {
            Add(type, property.Alias, property.PropertyType.PropertyEditorAlias);
        }

        return type;
    }

    private static T Fake<T>(Func<MethodInfo, object?[]?, object?> handler)
        where T : class
    {
        T proxy = DispatchProxy.Create<T, FakeProxyHandler>();
        ((FakeProxyHandler)(object)proxy).Callback = handler;
        return proxy;
    }
}
