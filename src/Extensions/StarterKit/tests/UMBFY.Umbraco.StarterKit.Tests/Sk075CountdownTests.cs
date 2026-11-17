using System.Text.Json.Nodes;
using UMBFY.Umbraco.StarterKit.Components.Marketing;
using UMBFY.Umbraco.StarterKit.Components.Rendering;
using UMBFY.Umbraco.StarterKit.Components.Schema;
using UMBFY.Umbraco.StarterKit.Components.Links;
using UMBFY.Umbraco.StarterKit.StarterSites;
using Xunit;

namespace UMBFY.Umbraco.StarterKit.Tests;

/// <summary>0.75: Countdown — picked target date, no invented timer, alignment and phone layout.</summary>
public sealed class Sk075CountdownTests
{
    private static readonly string Css = File.ReadAllText(Path.Combine(Root(), "src/Extensions/StarterKit/UMBFY.Umbraco.StarterKit/Client/public/umbfy-site.css")).ReplaceLineEndings("\n");
    private static readonly string Key = ComponentSchemaAliases.CountdownContentKey.ToString();

    [Theory]
    [InlineData("2030-06-15T09:00:00Z", "2030-06-15T09:00:00+00:00")]
    [InlineData("2030-06-15T14:30:00+05:30", "2030-06-15T09:00:00+00:00")]
    [InlineData("{\"date\":\"2030-06-15T14:30:00+05:30\",\"timeZone\":\"Asia/Kolkata\"}", "2030-06-15T09:00:00+00:00")]
    public void Parse_ReadsTypedTextAndThePickerValue(string stored, string expectedUtc) =>
        Assert.Equal(DateTimeOffset.Parse(expectedUtc, System.Globalization.CultureInfo.InvariantCulture), CountdownDate.Parse(stored));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("next friday")]
    [InlineData("{\"timeZone\":\"UTC\"}")]
    public void Parse_NoDateIsNull(string? stored) => Assert.Null(CountdownDate.Parse(stored));

    [Fact]
    public void PickerValue_IsWhatThePickerStores() =>
        Assert.Equal(
            "{\"date\":\"2030-06-15T09:00:00+00:00\",\"timeZone\":\"UTC\"}",
            CountdownDate.PickerJson(new DateTimeOffset(2030, 6, 15, 14, 30, 0, TimeSpan.FromHours(5.5))));

    [Fact]
    public void ConvertBlockJson_TurnsTextDatesIntoPickerValues_CurrentLegacyAndNested()
    {
        string current = $$"""{"layout":{},"contentData":[{"contentTypeKey":"{{Key}}","key":"a","values":[{"alias":"targetDate","value":"2030-06-15T09:00:00Z"},{"alias":"heading","value":"Launch"}]}]}""";
        JsonNode converted = JsonNode.Parse(CountdownDate.ConvertBlockJson(current)!)!;
        // Stored as JSON text, as the backoffice stores it (Umbraco's value converter reads nothing else).
        string value = converted["contentData"]![0]!["values"]![0]!["value"]!.GetValue<string>();
        Assert.Equal("{\"date\":\"2030-06-15T09:00:00+00:00\",\"timeZone\":\"UTC\"}", value);
        Assert.Equal("Launch", converted["contentData"]![0]!["values"]![1]!["value"]!.GetValue<string>());

        string legacy = $$"""{"contentData":[{"contentTypeKey":"{{Key}}","udi":"umb://element/1","targetDate":"2030-06-15T09:00:00Z"}]}""";
        Assert.Contains("timeZone", CountdownDate.ConvertBlockJson(legacy), StringComparison.Ordinal);

        // A countdown inside another block's value held as a JSON string.
        string nested = new JsonObject { ["contentData"] = new JsonArray(new JsonObject { ["values"] = new JsonArray(new JsonObject { ["alias"] = "inner", ["value"] = current }) }) }.ToJsonString();
        Assert.Contains("timeZone", CountdownDate.ConvertBlockJson(nested), StringComparison.Ordinal);
    }

    [Fact]
    public void ConvertBlockJson_LeavesEverythingElseAlone()
    {
        Assert.Null(CountdownDate.ConvertBlockJson("""{"contentData":[{"contentTypeKey":"00000000-0000-0000-0000-000000000001","values":[{"alias":"targetDate","value":"2030-06-15T09:00:00Z"}]}]}"""));
        // Already converted, or not a date: nothing to do (an editor's typo stays for them to see).
        string picked = $$"""{"contentData":[{"contentTypeKey":"{{Key}}","values":[{"alias":"targetDate","value":"{\"date\":\"2030-06-15T09:00:00+00:00\",\"timeZone\":\"UTC\"}"}]}]}""";
        Assert.Null(CountdownDate.ConvertBlockJson(picked));
        // A picker value held as an object (not readable by Umbraco's converter) becomes the string.
        string asObject = $$$"""{"contentData":[{"contentTypeKey":"{{{Key}}}","values":[{"alias":"targetDate","value":{"date":"2030-06-15T09:00:00+00:00","timeZone":"UTC"}}]}]}""";
        Assert.Equal(
            "{\"date\":\"2030-06-15T09:00:00+00:00\",\"timeZone\":\"UTC\"}",
            JsonNode.Parse(CountdownDate.ConvertBlockJson(asObject)!)!["contentData"]![0]!["values"]![0]!["value"]!.GetValue<string>());
        Assert.Null(CountdownDate.ConvertBlockJson($$"""{"contentData":[{"contentTypeKey":"{{Key}}","values":[{"alias":"targetDate","value":"soon"}]}]}"""));
        Assert.Null(CountdownDate.ConvertBlockJson("not json " + Key));
    }

    [Fact]
    public void Importer_StoresKitDatesAsThePickerValue()
    {
        BlueprintValueConverter converter = new(new EmptySchema(), new BlueprintReferences("Acme", new DateTime(2026, 10, 1)));
        BlueprintProperty target = new("targetDate", BlueprintValueConverter.DateTimeWithTimeZoneEditor, [], new Dictionary<Guid, BlueprintGridBlock>());
        Assert.Equal(
            "{\"date\":\"2030-06-15T09:00:00+00:00\",\"timeZone\":\"UTC\"}",
            converter.ElementValue(target, JsonValue.Create("2030-06-15T09:00:00Z"))!.GetValue<string>());
        Assert.Null(converter.ElementValue(target, JsonValue.Create("soon")));
    }

    [Fact]
    public void NoTargetDate_RendersNoTimer()
    {
        MarketingMarkupRenderer renderer = new(new FoundationMarkupRenderer(), new UmbfyLinkResolver());
        string html = renderer.RenderCountdown(new MarketingRenderModel<CountdownContent>(
            new CountdownContent("Launch", DateTimeOffset.MinValue), "stacked", StarterKitConstants.DefaultThemeId, "umbfy-component umbfy-component--countdown"));

        Assert.Contains("Launch", html, StringComparison.Ordinal);
        Assert.DoesNotContain("data-umbfy-countdown", html, StringComparison.Ordinal);
        Assert.Equal(DateTimeOffset.MinValue, SiteBuilder.Rendering.MarketingBlockMapper.ParseCountdownTarget(null));
    }

    [Fact]
    public void Heading_IsCentredLikeTheTimer_UnlessStartOrEndIsChosen()
    {
        MarketingMarkupRenderer renderer = new(new FoundationMarkupRenderer(), new UmbfyLinkResolver());
        CountdownContent content = new("Launch", DateTimeOffset.UtcNow.AddDays(3));
        string Render(string classes) => renderer.RenderCountdown(new MarketingRenderModel<CountdownContent>(content, "stacked", StarterKitConstants.DefaultThemeId, classes));

        Assert.Contains("umbfy-heading--align-center", Render("umbfy-component umbfy-component--countdown"), StringComparison.Ordinal);
        Assert.Contains("umbfy-heading--align-end", Render("umbfy-component umbfy-component--countdown umbfy-text-end"), StringComparison.Ordinal);
        Assert.Contains("umbfy-heading--align-start", Render("umbfy-component umbfy-component--countdown umbfy-text-start"), StringComparison.Ordinal);
    }

    [Fact]
    public void Stylesheet_PhoneGrid_InlineWraps_MinimalSeparators_EndAlignedHeadings()
    {
        Assert.Contains("grid-template-columns: repeat(2, minmax(0, 1fr)); justify-items: center;", Css, StringComparison.Ordinal);
        Assert.Contains(".umbfy-countdown__unit + .umbfy-countdown__unit::before {\n  content: \":\";", Css, StringComparison.Ordinal);
        Assert.DoesNotContain("variant-minimal .umbfy-countdown__label { display: none; }", Css, StringComparison.Ordinal);
        Assert.Contains(".umbfy-text-end .umbfy-section-header { margin-inline: auto 0; }", Css, StringComparison.Ordinal);
        // Inline units wrap whole on phones instead of squeezing their side-by-side labels into grid cells.
        Assert.Contains(".umbfy-countdown--inline .umbfy-countdown__units { display: flex; }", Css, StringComparison.Ordinal);
    }

    private sealed class EmptySchema : IBlueprintSchema
    {
        public BlueprintContentType? Get(string alias) => null;

        public BlueprintContentType? Get(Guid key) => null;
    }

    private static string Root()
    {
        string? dir = AppContext.BaseDirectory;
        while (dir is not null && !File.Exists(Path.Combine(dir, "UMBFY.Umbraco.Ecosystem.sln")))
        {
            dir = Path.GetDirectoryName(dir);
        }

        return dir ?? throw new InvalidOperationException("Repository root not found.");
    }
}
