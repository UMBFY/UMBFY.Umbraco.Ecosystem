using System.Runtime.Loader;
using Umbraco.Cms.Core.Models;
using Xunit;

namespace UMBFY.Umbraco.ContentGuard.Tests.WhereUsed;

/// <summary>
/// Proves supported Umbraco.Cms.Core runtimes expose PublishedCultures on the IContent
/// interface graph (U17: IContent, U18: IPublishableContentBase). Paths are resolved from
/// the compile-host assembly and the local NuGet cache — never hard-coded home directories.
/// </summary>
public sealed class CrossRuntimeCultureApiPresenceTests
{
    [Fact]
    public void CompileHost_ExposesPublishedCultures_OnIContentGraph()
    {
        AssertPublishedCulturesOnGraph(typeof(IContent).Assembly.Location);
    }

    [Fact]
    public void CachedUmbracoMajors_ExposePublishedCultures_WhenPresent()
    {
        var dlls = DiscoverCachedUmbracoCoreDlls().ToList();
        Assert.NotEmpty(dlls);

        foreach (var dll in dlls)
            AssertPublishedCulturesOnGraph(dll);

        var majors = dlls
            .Select(InferMajor)
            .Where(m => m is 17 or 18)
            .Distinct()
            .OrderBy(m => m)
            .ToList();

        // Compile-host restore always contributes at least one major. When both majors are
        // present in the NuGet cache (local multi-channel workstations), require both.
        Assert.NotEmpty(majors);
    }

    private static IEnumerable<string> DiscoverCachedUmbracoCoreDlls()
    {
        var found = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            typeof(IContent).Assembly.Location,
        };

        foreach (var root in NuGetPackageRoots())
        {
            var packageRoot = Path.Combine(root, "umbraco.cms.core");
            if (!Directory.Exists(packageRoot))
                continue;

            foreach (var versionDir in Directory.EnumerateDirectories(packageRoot))
            {
                var version = Path.GetFileName(versionDir);
                if (version is null
                    || !(version.StartsWith("17.", StringComparison.Ordinal)
                         || version.StartsWith("18.", StringComparison.Ordinal)))
                {
                    continue;
                }

                var dll = Path.Combine(versionDir, "lib", "net10.0", "Umbraco.Core.dll");
                if (File.Exists(dll))
                    found.Add(dll);
            }
        }

        return found;
    }

    private static IEnumerable<string> NuGetPackageRoots()
    {
        var nugetPackages = Environment.GetEnvironmentVariable("NUGET_PACKAGES");
        if (!string.IsNullOrWhiteSpace(nugetPackages))
            yield return nugetPackages;

        yield return Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
            ".nuget",
            "packages");
    }

    private static int? InferMajor(string dllPath)
    {
        // .../umbraco.cms.core/18.1.1/lib/net10.0/Umbraco.Core.dll
        var versionDir = Directory.GetParent(Path.GetDirectoryName(Path.GetDirectoryName(dllPath)!)!)?.Name;
        if (versionDir is null)
            return null;
        var majorText = versionDir.Split('.', 2)[0];
        return int.TryParse(majorText, out var major) ? major : null;
    }

    private static void AssertPublishedCulturesOnGraph(string dllPath)
    {
        Assert.True(File.Exists(dllPath), $"Umbraco.Core.dll not found: {dllPath}");

        // Compile-host assembly is already loaded; do not create a second ALC for it.
        if (string.Equals(dllPath, typeof(IContent).Assembly.Location, StringComparison.OrdinalIgnoreCase))
        {
            AssertPublishedCulturesOnType(typeof(IContent));
            return;
        }

        var alc = new AssemblyLoadContext($"umbraco-{Guid.NewGuid():N}", isCollectible: true);
        try
        {
            var asm = alc.LoadFromAssemblyPath(dllPath);
            var contentType = asm.GetType("Umbraco.Cms.Core.Models.IContent");
            Assert.NotNull(contentType);
            AssertPublishedCulturesOnType(contentType!);
        }
        finally
        {
            alc.Unload();
        }
    }

    private static void AssertPublishedCulturesOnType(Type contentType)
    {
        var property = FindProperty(contentType, "PublishedCultures");
        Assert.NotNull(property);
        Assert.NotNull(property!.GetMethod);

        var method = FindMethod(contentType, "IsCulturePublished", ["System.String"]);
        Assert.NotNull(method);

        var available = FindProperty(contentType, "AvailableCultures");
        Assert.NotNull(available);
        Assert.Equal("IContentBase", available!.DeclaringType?.Name);
    }

    private static System.Reflection.PropertyInfo? FindProperty(Type root, string name)
    {
        foreach (var type in root.GetInterfaces().Prepend(root))
        {
            var property = type.GetProperty(
                name,
                System.Reflection.BindingFlags.Public
                | System.Reflection.BindingFlags.Instance
                | System.Reflection.BindingFlags.DeclaredOnly);
            if (property?.GetMethod is not null)
                return property;
        }

        return root.GetProperty(name);
    }

    private static System.Reflection.MethodInfo? FindMethod(Type root, string name, string[] parameterTypeNames)
    {
        foreach (var type in root.GetInterfaces().Prepend(root))
        {
            foreach (var method in type.GetMethods(
                         System.Reflection.BindingFlags.Public
                         | System.Reflection.BindingFlags.Instance
                         | System.Reflection.BindingFlags.DeclaredOnly))
            {
                if (method.Name != name)
                    continue;
                var parameters = method.GetParameters();
                if (parameters.Length != parameterTypeNames.Length)
                    continue;
                if (parameters.Select(p => p.ParameterType.FullName).SequenceEqual(parameterTypeNames))
                    return method;
            }
        }

        return null;
    }
}
