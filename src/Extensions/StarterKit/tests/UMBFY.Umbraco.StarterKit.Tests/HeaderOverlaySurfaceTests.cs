using System.Text.RegularExpressions;
using Xunit;

namespace UMBFY.Umbraco.StarterKit.Tests;

/// <summary>
/// SK-R06 (#437): an Overlay / transparent header must stay transparent over the opening Hero.
/// The surface is a custom property, so a later plain <c>.umbfy-component--header</c> rule that re-declares
/// the default wins at equal specificity and paints the overlay solid. A clean host showed exactly that.
/// </summary>
public sealed class HeaderOverlaySurfaceTests
{
    private static readonly string Css = File.ReadAllText(Path.Combine(
        Root(), "src/Extensions/StarterKit/UMBFY.Umbraco.StarterKit/Client/public/umbfy-site.css"));

    [Fact]
    public void TheTransparentHeader_ClearsTheSurface()
    {
        int transparent = Css.IndexOf(".umbfy-header--transparent {", StringComparison.Ordinal);
        Assert.True(transparent > 0, "the transparent header rule is gone");
        string block = Css[transparent..Css.IndexOf('}', transparent)];
        Assert.Contains("--umbfy-header-surface: transparent", block, StringComparison.Ordinal);
    }

    [Fact]
    public void NoLaterPlainHeaderRule_PutsTheSolidSurfaceBack()
    {
        int transparent = Css.IndexOf(".umbfy-header--transparent {", StringComparison.Ordinal);

        // Single-class `.umbfy-component--header { … }` blocks: same specificity as the transparent rule,
        // so one after it that declares the surface would undo the transparency.
        foreach (Match m in Regex.Matches(Css, @"(?m)^\.umbfy-component--header\s*\{[^}]*\}"))
        {
            if (m.Value.Contains("--umbfy-header-surface", StringComparison.Ordinal))
            {
                Assert.True(
                    m.Index < transparent,
                    "a plain .umbfy-component--header rule re-declares --umbfy-header-surface after " +
                    ".umbfy-header--transparent, which paints Overlay headers solid over the Hero");
            }
        }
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
