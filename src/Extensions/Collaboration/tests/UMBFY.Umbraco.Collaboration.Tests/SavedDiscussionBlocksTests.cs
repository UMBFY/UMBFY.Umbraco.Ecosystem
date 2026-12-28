using System.Text.Json;
using UMBFY.Umbraco.Collaboration.Teamwork;
using Xunit;

namespace UMBFY.Umbraco.Collaboration.Tests;

public sealed class SavedDiscussionBlocksTests
{
    private readonly Guid _first = Guid.NewGuid(), _second = Guid.NewGuid(), _type = Guid.NewGuid();

    private string Graph(string editor, object[] layout, object[] exposures) => JsonSerializer.Serialize(new
    {
        layout = new Dictionary<string, object[]> { [editor] = layout },
        contentData = new[]
        {
            new { key = _first, contentTypeKey = _type, values = new[] { "Private content" } },
            new { key = _second, contentTypeKey = _type, values = new[] { "Private content" } },
        },
        settingsData = Array.Empty<object>(),
        expose = exposures,
    });

    private object Expose(Guid key, string? culture = null, string? segment = null) => new { contentKey = key, culture, segment };

    [Fact]
    public void List_Reordering_Does_Not_Change_Identity_And_Removing_Does_Not_Retarget()
    {
        const string editor = SavedDiscussionBlocks.List;
        object[] exposure = [Expose(_first), Expose(_second)];
        var before = SavedDiscussionBlocks.Read(Graph(editor, [new { contentKey = _first }, new { contentKey = _second }], exposure), editor, null);
        var after = SavedDiscussionBlocks.Read(Graph(editor, [new { contentKey = _second }, new { contentKey = _first }], exposure), editor, null);
        Assert.Equal((_first, "1"), (before[0].Key, before[0].Position));
        Assert.Equal((_first, "2"), (after[1].Key, after[1].Position));
        Assert.Equal(_type, after[1].TypeKey);
        var removed = SavedDiscussionBlocks.Read(Graph(editor, [new { contentKey = _second }], exposure), editor, null);
        Assert.Equal(_second, Assert.Single(removed).Key);
    }

    [Fact]
    public void Grid_Nested_Area_Uses_Layout_And_Exact_Exposure()
    {
        const string editor = SavedDiscussionBlocks.Grid;
        object[] layout = [new { contentKey = _first, areas = new[] { new { items = new[] { new { contentKey = _second } } } } }];
        string graph = Graph(editor, layout, [Expose(_first, "en-GB"), Expose(_second, "en-GB"), Expose(_second, "ar-SA", "segment")]);
        var english = SavedDiscussionBlocks.Read(graph, editor, "en-gb");
        Assert.Equal(2, english.Count);
        Assert.Equal((_second, "1.1.1"), (english[1].Key, english[1].Position));
        Assert.True(english[1].CultureExposure);
        Assert.Empty(SavedDiscussionBlocks.Read(graph, editor, "ar-SA"));
        Assert.Empty(SavedDiscussionBlocks.Read(graph, editor, null));
        // An exposed child must not be attached under a parent that is hidden for the selected variant.
        string hidden = Graph(editor, layout, [Expose(_first, "ar-SA"), Expose(_second, "en-GB")]);
        Assert.Empty(SavedDiscussionBlocks.Read(hidden, editor, "en-GB"));
    }

    [Fact]
    public void Invalid_Duplicate_Or_Unknown_Anchors_Fail_Closed()
    {
        const string editor = SavedDiscussionBlocks.List;
        Assert.Empty(SavedDiscussionBlocks.Read("not JSON", editor, null));
        Assert.Empty(SavedDiscussionBlocks.Read(Graph(editor, [new { contentKey = _first }, new { contentKey = _first }], [Expose(_first)]), editor, null));
        Assert.Empty(SavedDiscussionBlocks.Read(Graph(editor, [new { contentKey = Guid.NewGuid() }], [Expose(_first)]), editor, null));
        Assert.Empty(SavedDiscussionBlocks.Read(Graph(editor, [new { contentKey = _first }], [Expose(_first)]), "Umbraco.TextBox", null));
    }
}
