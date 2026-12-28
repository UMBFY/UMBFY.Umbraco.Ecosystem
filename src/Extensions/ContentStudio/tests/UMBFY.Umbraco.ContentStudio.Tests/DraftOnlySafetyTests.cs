using System.Reflection;
using System.Text.RegularExpressions;
using UMBFY.Umbraco.ContentStudio.Apply;
using UMBFY.Umbraco.ContentStudio.PageContent;
using UMBFY.Umbraco.ContentStudio.Translation;
using Xunit;

namespace UMBFY.Umbraco.ContentStudio.Tests;

/// <summary>
/// Enforceable static guards: Content Studio apply path never publishes, and never writes Umbraco content tables via SQL.
/// </summary>
public sealed class DraftOnlySafetyTests
{
    private static readonly Assembly Package = typeof(ProposalApplyService).Assembly;

    private static readonly Regex ForbiddenPublishApis = new(
        @"\b(UpdateAndPublishAsync|PublishAsync|Publish\s*\(|UnpublishAsync|Unpublish\s*\(|Schedule\w*Async)\b",
        RegexOptions.Compiled);

    private static readonly Regex ForbiddenContentTableSql = new(
        @"\b(umbracoNode|umbracoContent|umbracoContentVersion|umbracoPropertyData|umbracoDocument)\b",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    [Fact]
    public void ApplyPathTypes_DoNotReferencePublishApis()
    {
        Type[] applyTypes =
        [
            typeof(ProposalApplyService),
            typeof(ProposalRevertService),
            typeof(UmbracoContentStudioDraftWriter),
            typeof(IContentStudioDraftWriter),
            typeof(IContentStudioPageCreator),
            typeof(UmbracoContentStudioPageCreator),
            typeof(PageContentService),
            typeof(TranslationService),
            typeof(UmbracoTranslationContent),
        ];

        foreach (Type type in applyTypes)
        {
            string? path = FindSource(type.Name + ".cs");
            Assert.True(path is not null, $"Could not locate source for {type.Name}");
            string source = StripComments(File.ReadAllText(path));
            Assert.False(
                ForbiddenPublishApis.IsMatch(source),
                $"{type.Name} must not call publish/schedule/unpublish APIs.");
            Assert.DoesNotContain("UpdateAndPublishAsync", source, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void PackageSources_DoNotWriteUmbracoContentTablesViaSql()
    {
        string root = FindPackageRoot();
        foreach (string file in Directory.EnumerateFiles(root, "*.cs", SearchOption.AllDirectories))
        {
            if (file.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal)
                || file.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.Ordinal))
            {
                continue;
            }

            string source = File.ReadAllText(file);
            // Allow comments that mention table names in docs-style remarks, but fail executable SQL fragments.
            foreach (Match match in ForbiddenContentTableSql.Matches(source))
            {
                int lineStart = source.LastIndexOf('\n', match.Index) + 1;
                int lineEnd = source.IndexOf('\n', match.Index);
                if (lineEnd < 0)
                    lineEnd = source.Length;
                string line = source[lineStart..lineEnd].Trim();
                if (line.StartsWith("//", StringComparison.Ordinal) || line.StartsWith("*", StringComparison.Ordinal))
                    continue;
                if (line.Contains("SELECT", StringComparison.OrdinalIgnoreCase)
                    || line.Contains("UPDATE", StringComparison.OrdinalIgnoreCase)
                    || line.Contains("INSERT", StringComparison.OrdinalIgnoreCase)
                    || line.Contains("DELETE", StringComparison.OrdinalIgnoreCase)
                    || line.Contains("FROM ", StringComparison.OrdinalIgnoreCase))
                {
                    Assert.Fail($"{Path.GetFileName(file)} references Umbraco content table in SQL: {line}");
                }
            }
        }
    }

    [Fact]
    public void DraftWriter_OnlySavesDrafts_AndNeverReplacesTheWholePage()
    {
        string source = StripComments(File.ReadAllText(FindSource("UmbracoContentStudioDraftWriter.cs")!));
        Assert.Contains("_content.Save(", source, StringComparison.Ordinal);
        Assert.DoesNotContain("Publish", source, StringComparison.Ordinal);

        // The editing service clears or converts every field that the change does not mention.
        Assert.DoesNotContain("IContentEditingService", source, StringComparison.Ordinal);
    }

    private static string StripComments(string source)
    {
        source = Regex.Replace(source, @"/\*.*?\*/", string.Empty, RegexOptions.Singleline);
        source = Regex.Replace(source, @"//.*?$", string.Empty, RegexOptions.Multiline);
        return source;
    }

    [Fact]
    public void CorePackage_HasNoConcreteOpenAiReference()
    {
        Assert.DoesNotContain(
            Package.GetReferencedAssemblies(),
            a => a.Name is "UMBFY.Umbraco.ContentStudio.AI.OpenAI");
    }

    private static string FindPackageRoot()
    {
        // Test bin is …/ContentStudio/tests/…/bin/{channel}/{config}/netX.Y/
        // Six levels up reaches the ContentStudio folder that contains the package project.
        string fromTests = Path.GetFullPath(Path.Combine(
            AppContext.BaseDirectory,
            "..", "..", "..", "..", "..", "..",
            "UMBFY.Umbraco.ContentStudio"));
        if (File.Exists(Path.Combine(fromTests, "UMBFY.Umbraco.ContentStudio.csproj")))
            return fromTests;

        string? dir = Path.GetDirectoryName(typeof(ProposalApplyService).Assembly.Location);
        while (dir is not null)
        {
            string candidate = Path.Combine(dir, "UMBFY.Umbraco.ContentStudio.csproj");
            if (File.Exists(candidate))
                return dir;
            dir = Path.GetDirectoryName(dir);
        }

        throw new DirectoryNotFoundException("ContentStudio package root not found.");
    }

    private static string? FindSource(string fileName)
    {
        string root = FindPackageRoot();
        return Directory.EnumerateFiles(root, fileName, SearchOption.AllDirectories).FirstOrDefault();
    }
}
