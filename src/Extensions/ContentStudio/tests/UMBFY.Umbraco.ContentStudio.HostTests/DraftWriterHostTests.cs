using System.Text.Json;
using UMBFY.Umbraco.ContentStudio.Apply;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Models.ContentEditing;
using Umbraco.Cms.Core.Services;
using Xunit;

namespace UMBFY.Umbraco.ContentStudio.HostTests;

/// <summary>Accepting better text on a page whose header, logo and links are picked in other fields.</summary>
[Collection(ContentStudioHostCollection.Name)]
public sealed class DraftWriterHostTests(ContentStudioHost host)
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task AcceptedText_ChangesOnlyThatField(bool varies)
    {
        string? culture = varies ? ContentStudioHost.English : null;
        IContent page = await CreatePageAsync(varies);
        string[] before = Stored(page);

        ContentStudioDraftWriteResult result = await host.Get<IContentStudioDraftWriter>().UpdateDraftAsync(
            page.Key,
            new ContentUpdateModel { Properties = [new PropertyValueModel { Alias = "title", Value = "Better title", Culture = ContentStudioHost.English }] },
            host.Admin.Key);

        Assert.True(result.Success, result.FailureMessage);
        IContent saved = host.Get<IContentService>().GetById(page.Id)!;
        Assert.Equal("Better title", saved.GetValue<string>("title", culture));
        Assert.Equal(before, Stored(saved));
        Assert.False(saved.Published);
        Assert.Equal(saved.VersionId.ToString(), result.AfterContentVersionId);
    }

    /// <summary>Everything except the changed field, exactly as Umbraco stores it.</summary>
    private static string[] Stored(IContent page) =>
    [
        .. page.Properties.Where(p => p.Alias != "title").OrderBy(p => p.Alias, StringComparer.Ordinal)
            .SelectMany(p => p.Values.Select(v => $"{p.Alias} [{v.Culture}] {v.EditedValue}")),
    ];

    private async Task<IContent> CreatePageAsync(bool varies)
    {
        IDataType text = await host.DataTypeAsync(Constants.DataTypes.Guids.TextstringGuid);
        IDataType image = await host.DataTypeAsync(Constants.DataTypes.Guids.MediaPicker3SingleImageGuid);
        string id = Guid.NewGuid().ToString("N")[..8];
        async Task<IDataType> EditorAsync(string alias) =>
            await host.DataTypeAsync(host.LinkCard.PropertyTypes.Single(p => p.Alias == alias).DataTypeKey);
        IContentType type = await host.TypeAsync($"site{id}", element: false, varies,
            ("title", text, false), ("header", await EditorAsync("owner"), false), ("settings", await EditorAsync("related"), false),
            ("logo", image, false), ("button", await EditorAsync("target"), false), ("sections", varies ? host.Grid : host.PlainGrid, false));

        IMediaService media = host.Get<IMediaService>();
        IMedia logo = media.CreateMedia("Logo", Constants.System.Root, Constants.Conventions.MediaTypes.Image);
        Assert.True(media.Save(logo).Success);

        string? culture = varies ? ContentStudioHost.English : null;
        string link = new GuidUdi(Constants.UdiEntityType.Document, host.Home.Key).ToString();
        string picked = JsonSerializer.Serialize(new[] { new { key = Guid.NewGuid(), mediaKey = logo.Key, mediaTypeAlias = "Image", crops = Array.Empty<object>(), focalPoint = (object?)null } });
        string button = JsonSerializer.Serialize(new[] { new { name = "Read more", udi = link, queryString = "#top" } });
        IContentService content = host.Get<IContentService>();
        IContent page = content.Create($"Site {id}", Constants.System.Root, type.Alias);
        if (varies)
            page.SetCultureName($"Site {id}", culture);
        page.SetValue("title", "Title", culture);
        page.SetValue("header", link, culture);
        page.SetValue("settings", link, culture);
        page.SetValue("logo", picked, culture);
        page.SetValue("button", button, culture);
        page.SetValue("sections", Blocks(link, button), culture);
        Assert.True(content.Save(page).Success);
        return content.GetById(page.Id)!;
    }

    private string Blocks(string link, string button)
    {
        Guid card = Guid.NewGuid();
        return JsonSerializer.Serialize(new
        {
            layout = new Dictionary<string, object>
            {
                ["Umbraco.BlockGrid"] = new[]
                {
                    new { contentKey = card, settingsKey = (Guid?)null, columnSpan = 12, rowSpan = 1, areas = Array.Empty<object>() },
                },
            },
            contentData = new object[]
            {
                new
                {
                    contentTypeKey = host.LinkCard.Key,
                    key = card,
                    values = new[] { Value("headline", "Card"), Value("target", button), Value("owner", link), Value("related", link) },
                },
            },
            settingsData = Array.Empty<object>(),
            expose = new[] { new { contentKey = card, culture = (string?)null, segment = (string?)null } },
        });

        static object Value(string alias, string value) => new { alias, culture = (string?)null, segment = (string?)null, value };
    }
}
