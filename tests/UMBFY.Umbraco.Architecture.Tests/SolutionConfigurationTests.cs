using Xunit;

namespace UMBFY.Umbraco.Architecture.Tests;

public sealed class SolutionConfigurationTests
{
    [Fact]
    public void EverySolutionTestProject_HasRestoreAndBuildMappings()
    {
        // CI restores the solution, then builds the affected test projects with --no-restore.
        // A project can appear in the solution's project list but be omitted from that restore
        // when its project configuration mappings are missing.
        const string solutionName = "UMBFY.Umbraco.Ecosystem.sln";
        DirectoryInfo? root = new(AppContext.BaseDirectory);
        while (root is not null && !File.Exists(Path.Combine(root.FullName, solutionName)))
        {
            root = root.Parent;
        }

        Assert.NotNull(root);
        string[] lines = File.ReadAllLines(Path.Combine(root!.FullName, solutionName));
        string[][] testProjects = lines
            .Where(line => line.StartsWith("Project(", StringComparison.Ordinal))
            .Select(line => line.Split('"'))
            .Where(parts => parts.Length >= 8
                && (parts[5].EndsWith("Tests.csproj", StringComparison.OrdinalIgnoreCase)
                    || parts[5].EndsWith("Test.csproj", StringComparison.OrdinalIgnoreCase)))
            .ToArray();
        Assert.NotEmpty(testProjects);

        string[] configurations = ["Debug|Any CPU", "Debug|x64", "Debug|x86", "Release|Any CPU", "Release|x64", "Release|x86"];
        foreach (string[] project in testProjects)
        {
            foreach (string configuration in configurations)
            {
                foreach (string mapping in new[] { "ActiveCfg", "Build.0" })
                {
                    string prefix = $"{project[7]}.{configuration}.{mapping} = ";
                    Assert.True(lines.Any(line => line.TrimStart().StartsWith(prefix, StringComparison.OrdinalIgnoreCase)),
                        $"{project[5]} is missing the {configuration}.{mapping} solution mapping.");
                }
            }
        }
    }
}
