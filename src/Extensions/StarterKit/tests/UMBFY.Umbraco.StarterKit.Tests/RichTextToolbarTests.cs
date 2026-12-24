using System.Text.Json;
using UMBFY.Umbraco.StarterKit.Components.Schema;
using Xunit;

namespace UMBFY.Umbraco.StarterKit.Tests;

/// <summary>0.105: the package Rich Text ships with a toolbar (Source included); a site's own toolbar is kept.</summary>
public sealed class RichTextToolbarTests
{
    [Fact]
    public void An_empty_configuration_gets_the_toolbar_and_a_configured_one_is_left_alone()
    {
        Assert.True(StarterKitDataTypeInstaller.NeedsRichTextToolbar(new Dictionary<string, object>()));
        Assert.True(StarterKitDataTypeInstaller.NeedsRichTextToolbar(new Dictionary<string, object> { ["toolbar"] = "[]" }));
        Assert.False(StarterKitDataTypeInstaller.NeedsRichTextToolbar(new Dictionary<string, object>
        {
            ["toolbar"] = "[[[\"Umb.Tiptap.Toolbar.Bold\"]]]",
        }));
        Assert.False(StarterKitDataTypeInstaller.NeedsRichTextToolbar(
            StarterKitDataTypeInstaller.WithRichTextToolbar(new Dictionary<string, object>())));
    }

    [Fact]
    public void Setting_the_toolbar_keeps_the_sites_other_settings()
    {
        Dictionary<string, object> result = StarterKitDataTypeInstaller.WithRichTextToolbar(
            new Dictionary<string, object> { ["maxImageSize"] = 1200, ["stylesheets"] = "x" });

        Assert.Equal(1200, result["maxImageSize"]);
        Assert.Equal("x", result["stylesheets"]);
        Assert.Equal("medium", result["overlaySize"]);
    }

    [Fact]
    public void The_toolbar_has_source_view_and_every_button_has_its_extension()
    {
        string[] buttons = StarterKitDataTypeCatalog.RichTextToolbar.SelectMany(row => row).SelectMany(group => group).ToArray();
        Assert.Contains("Umb.Tiptap.Toolbar.SourceEditor", buttons);
        Assert.Equal(buttons.Length, buttons.Distinct().Count());

        // Buttons for text the theme owns, and Embed (its iframe is removed by the render sanitiser), stay out.
        Assert.DoesNotContain(buttons, b => b.Contains("Font", StringComparison.Ordinal) || b.Contains("TextColor", StringComparison.Ordinal));
        Assert.DoesNotContain("Umb.Tiptap.Toolbar.EmbeddedMedia", buttons);
        Assert.DoesNotContain("Umb.Tiptap.Toolbar.Heading1", buttons);

        HashSet<string> extensions = [.. StarterKitDataTypeCatalog.RichTextExtensions];
        Dictionary<string, string> needs = new()
        {
            ["Heading"] = "Umb.Tiptap.Heading", ["Bold"] = "Umb.Tiptap.Bold", ["Italic"] = "Umb.Tiptap.Italic",
            ["Underline"] = "Umb.Tiptap.Underline", ["Strike"] = "Umb.Tiptap.Strike", ["Subscript"] = "Umb.Tiptap.Subscript",
            ["Superscript"] = "Umb.Tiptap.Superscript", ["TextAlign"] = "Umb.Tiptap.TextAlign",
            ["BulletList"] = "Umb.Tiptap.BulletList", ["OrderedList"] = "Umb.Tiptap.OrderedList",
            ["Blockquote"] = "Umb.Tiptap.Blockquote", ["HorizontalRule"] = "Umb.Tiptap.HorizontalRule",
            ["Link"] = "Umb.Tiptap.Link", ["Anchor"] = "Umb.Tiptap.Anchor", ["MediaPicker"] = "Umb.Tiptap.Image",
            ["Table"] = "Umb.Tiptap.Table",
        };
        foreach (string button in buttons)
        {
            string name = button["Umb.Tiptap.Toolbar.".Length..];
            foreach ((string prefix, string extension) in needs)
            {
                if (name.StartsWith(prefix, StringComparison.Ordinal))
                {
                    Assert.Contains(extension, extensions);
                }
            }
        }

        Assert.Contains("Umb.Tiptap.RichTextEssentials", extensions);
        Assert.Contains("Umb.Tiptap.WordCount", extensions);
    }

    [Fact]
    public void The_configuration_serialises_as_the_backoffice_reads_it()
    {
        string json = JsonSerializer.Serialize(StarterKitDataTypeInstaller.WithRichTextToolbar(new Dictionary<string, object>()));
        Assert.Contains("\"toolbar\":[[[\"Umb.Tiptap.Toolbar.SourceEditor\"", json, StringComparison.Ordinal);
        Assert.Contains("\"statusbar\":[[\"Umb.Tiptap.Statusbar.ElementPath\"],[\"Umb.Tiptap.Statusbar.WordCount\"]]", json, StringComparison.Ordinal);
    }
}
