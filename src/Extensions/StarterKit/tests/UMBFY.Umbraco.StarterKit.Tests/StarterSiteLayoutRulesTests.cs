using System.Text.Json.Nodes;
using UMBFY.Umbraco.StarterKit.StarterSites;
using Xunit;

namespace UMBFY.Umbraco.StarterKit.Tests;

/// <summary>
/// Page-composition rules every themed starter site keeps, so a freshly installed site reads as designed rather than
/// as a stack of blocks. The Blank Website is a bare template (and its Component library lists every block on
/// purpose), so it is outside these rules.
/// </summary>
public sealed class StarterSiteLayoutRulesTests
{
    private static readonly EmbeddedStarterSiteCatalog Catalog = new();

    /// <summary>A page whose own form, or whose own subscription, is already its next step.</summary>
    private static readonly HashSet<string> NextStepBlocks = ["cta", "contactForm", "newsletter"];

    /// <summary>Pages that are a next step themselves, or legal and error pages that should not sell.</summary>
    // Utility pages: the form, the policy, the results or the 404 is the point of the page.
    private static readonly HashSet<string> NoCallToAction = ["contact", "privacy", "terms", "not-found", "search"];

    public static TheoryData<string> ThemedKits()
    {
        TheoryData<string> data = [];
        foreach (StarterSiteBlueprint kit in Catalog.All.Where(k => k.Id != "blank"))
        {
            data.Add(kit.Id);
        }

        return data;
    }

    private static string Background(JsonObject block) =>
        (string?)block["settings"]?["background"]?["colorTokenId"] ?? (string?)block["settings"]?["background"]?["kind"] ?? string.Empty;

    [Theory]
    [MemberData(nameof(ThemedKits))]
    public void NoPage_RunsMoreThanThreePlainSectionsInARow(string kit)
    {
        // Four or more sections on the bare page background read as one undivided wall; a tinted, dark or brand
        // band between them gives the page its rhythm. A hero starts a new run.
        foreach (BlueprintPage page in Catalog.Find(kit)!.AllPages())
        {
            int run = 0;
            foreach (JsonObject block in page.Blocks.OfType<JsonObject>())
            {
                run = (string?)block["type"] == "hero" || Background(block).Length > 0 ? 0 : run + 1;
                Assert.True(run <= 3, $"{kit} › {page.Ref}: four plain sections in a row, ending at '{block["type"]}'.");
            }
        }
    }

    [Theory]
    [MemberData(nameof(ThemedKits))]
    public void NoTwoNeighbouringSections_ShareTheSameBand(string kit)
    {
        foreach (BlueprintPage page in Catalog.Find(kit)!.AllPages())
        {
            JsonObject[] blocks = page.Blocks.OfType<JsonObject>().ToArray();
            for (int i = 1; i < blocks.Length; i++)
            {
                string band = Background(blocks[i]);
                Assert.False(band.Length > 0 && band == Background(blocks[i - 1]),
                    $"{kit} › {page.Ref}: '{blocks[i - 1]["type"]}' and '{blocks[i]["type"]}' run together on {band}.");
            }
        }
    }

    [Theory]
    [MemberData(nameof(ThemedKits))]
    public void EveryPage_EndsWithANextStep(string kit)
    {
        // A visitor who reads to the bottom is offered something to do.
        foreach (BlueprintPage page in Catalog.Find(kit)!.AllPages().Where(p => p.Blocks.Count > 0 && !NoCallToAction.Contains(p.Ref)))
        {
            string last = (string)page.Blocks.OfType<JsonObject>().Last()["type"]!;
            Assert.True(NextStepBlocks.Contains(last), $"{kit} › {page.Ref} ends with '{last}', not a call to action.");
        }
    }

    [Theory]
    [MemberData(nameof(ThemedKits))]
    public void NoPage_AsksForTheSameThingTwice(string kit)
    {
        // A newsletter signup followed by a banner that also asks for the email is one ask made twice.
        foreach (BlueprintPage page in Catalog.Find(kit)!.AllPages())
        {
            JsonObject[] blocks = page.Blocks.OfType<JsonObject>().ToArray();
            bool signup = blocks.Any(b => (string?)b["type"] == "newsletter");
            Assert.False(signup && blocks.Any(b => (string?)b["type"] == "cta"
                    && ((string?)b["heading"] ?? string.Empty).Contains("inbox", StringComparison.OrdinalIgnoreCase)),
                $"{kit} › {page.Ref}: a newsletter signup and a banner asking for the same email.");
        }
    }
}
