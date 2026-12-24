using System.Text.RegularExpressions;
using Xunit;

namespace UMBFY.Umbraco.EnvironmentManager.Tests.Persistence;

/// <summary>
/// On SQLite a write that reads first can wait until it times out once Umbraco's own jobs have written. So every write
/// starts as the writer, through <c>CreateWriteScope</c> or <c>WriteAsync</c>.
/// </summary>
public sealed class WriteScopeTests
{
    [Fact]
    public void Stores_WriteOnlyInAWriteScope()
    {
        string[] offenders = SourceFiles("Persistence")
            .Where(f => Path.GetFileName(f) != "EnvironmentManagerScopeExtensions.cs")
            .Where(f => File.ReadAllText(f).Contains(".CreateScope()", StringComparison.Ordinal))
            .Select(f => Path.GetFileName(f))
            .ToArray();

        Assert.Empty(offenders);
    }

    [Fact]
    public void UmbracoSchemaSaves_RunInAWriteScope()
    {
        var save = new Regex(
            @"(?<!WriteAsync\(\(\) => )_(contentTypes|dataTypes|templates|dictionary|languages|domains)\s*\.(Create|Update|Delete|UpdateDomains)Async\(");

        string[] offenders = SourceFiles("Mutations").Concat(SourceFiles("Services"))
            .Where(f => save.IsMatch(File.ReadAllText(f)))
            .Select(f => Path.GetFileName(f))
            .ToArray();

        Assert.Empty(offenders);
    }

    private static string[] SourceFiles(string folder)
    {
        for (DirectoryInfo? dir = new(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            string path = Path.Combine(
                dir.FullName, "src", "Extensions", "EnvironmentManager", "UMBFY.Umbraco.EnvironmentManager", folder);
            if (Directory.Exists(path))
            {
                string[] files = Directory.GetFiles(path, "*.cs", SearchOption.AllDirectories);
                Assert.NotEmpty(files);
                return files;
            }
        }

        throw new DirectoryNotFoundException(folder);
    }
}
