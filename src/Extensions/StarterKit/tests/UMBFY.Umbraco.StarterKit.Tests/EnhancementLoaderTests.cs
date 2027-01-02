using System.Reflection;
using System.Text.RegularExpressions;
using Xunit;

namespace UMBFY.Umbraco.StarterKit.Tests;

/// <summary>
/// 0.105: a page loads the header menu, Back to top and umbfy-enhance.js; the loader imports every other
/// enhancement script only when the page has its markup. The release performance budget is ten scripts a page.
/// </summary>
public sealed class EnhancementLoaderTests
{
    private static readonly string Public = "src/Extensions/StarterKit/UMBFY.Umbraco.StarterKit/Client/public";

    [Fact]
    public void Every_page_writes_three_scripts_and_no_more()
    {
        string helpers = Read("src/Extensions/StarterKit/UMBFY.Umbraco.StarterKit/SiteBuilder/UmbfyHtmlHelperExtensions.cs");
        int start = helpers.IndexOf("public static IHtmlContent UmbfyScripts", StringComparison.Ordinal);
        string body = helpers[start..helpers.IndexOf(");", start, StringComparison.Ordinal)];
        Assert.Equal(
            ["umbfy-mobile-nav.js", "umbfy-back-to-top.js", "umbfy-enhance.js"],
            Regex.Matches(body, @"umbfy-[a-z-]+\.js").Select(m => m.Value));
    }

    [Fact]
    public void The_loader_covers_every_other_enhancement_script_with_the_selector_that_script_reads()
    {
        string loader = Read(Public + "/umbfy-enhance.js");
        Dictionary<string, string> features = Regex.Matches(loader, @"\[""(umbfy-[a-z-]+\.js)"", (?:""([^""]+)""|'([^']+)')\]")
            .ToDictionary(m => m.Groups[1].Value, m => m.Groups[2].Success ? m.Groups[2].Value : m.Groups[3].Value);

        string[] expected =
        [
            "umbfy-tabs.js", "umbfy-countdown.js", "umbfy-forms.js", "umbfy-hero-video.js", "umbfy-hero-slider.js", "umbfy-carousel.js", "umbfy-stats.js",
            "umbfy-lightbox.js", "umbfy-embed.js", "umbfy-code.js", "umbfy-bg-video.js",
        ];
        Assert.Equal(expected.Order(), features.Keys.Order());

        foreach ((string file, string selectors) in features)
        {
            string script = Read(Public + "/" + file);

            // Each script finds its elements itself; the loader's selector must name at least one of the same
            // hooks, or the script would never be loaded on the page it is for.
            string[] hooks = Regex.Matches(selectors, @"\[([a-z-]+)|\.([a-z][a-z-]+)")
                .Select(m => m.Groups[1].Success ? m.Groups[1].Value : m.Groups[2].Value)
                .ToArray();
            Assert.Contains(hooks, hook => script.Contains(hook, StringComparison.Ordinal));
        }
    }

    [Fact]
    public void Front_end_files_are_linked_with_the_package_version()
    {
        // #268: the files are served with no Cache-Control, so an unversioned URL lets a returning visitor keep an
        // old stylesheet or script after an upgrade.
        Assert.Matches(@"^\d+\.\d+\.\d+", StarterKitAssets.Version);
        Assert.Equal("/App_Plugins/UMBFY.StarterKit/umbfy-site.css?v=" + StarterKitAssets.Version, StarterKitAssets.Url("umbfy-site.css"));
        Assert.Contains("umbfy-enhance.js?v=" + StarterKitAssets.Version, UMBFY.Umbraco.StarterKit.SiteBuilder.UmbfyHtmlHelperExtensions.UmbfyScripts(null!).ToString(), StringComparison.Ordinal);

        // No tag in the package's source names a front-end file by a literal, unversioned path.
        string package = Path.Combine(Root(), "src/Extensions/StarterKit/UMBFY.Umbraco.StarterKit");
        string[] literal = Directory.EnumerateFiles(package, "*.cs", SearchOption.AllDirectories)
            .Concat(Directory.EnumerateFiles(package, "*.cshtml", SearchOption.AllDirectories))
            .Where(f => !Regex.IsMatch(f, @"[\\/](obj|bin)[\\/]"))
            .Where(f => Regex.IsMatch(File.ReadAllText(f), @"(src|href)=\\""(""\s*\+\s*StarterKitConstants\.StaticAssetsPath|[^""]*App_Plugins/UMBFY\.StarterKit/umbfy-)"))
            .Select(f => Path.GetRelativePath(package, f))
            .ToArray();
        Assert.Empty(literal);
    }

    [Fact]
    public void The_loader_imports_each_script_with_its_own_version_query()
    {
        string loader = Read(Public + "/umbfy-enhance.js");
        Assert.Contains("const version = new URL(import.meta.url).search;", loader, StringComparison.Ordinal);
        Assert.Contains("url.search = version;", loader, StringComparison.Ordinal);
    }

    private static string Read(string relative) => File.ReadAllText(Path.Combine(Root(), relative));

    private static string Root()
    {
        string dir = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location)!;
        while (!File.Exists(Path.Combine(dir, "UMBFY.Umbraco.Ecosystem.sln")))
        {
            dir = Path.GetDirectoryName(dir)!;
        }

        return dir;
    }
}
