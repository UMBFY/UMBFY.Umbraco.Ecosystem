using System.Runtime.Loader;
using Xunit;

namespace UMBFY.Umbraco.ContentGuard.Tests.WhereUsed;

/// <summary>
/// Proves both supported Umbraco.Cms.Core runtimes expose PublishedCultures somewhere on the
/// IContent interface graph (U17: IContent, U18: IPublishableContentBase), which is what
/// <see cref="UMBFY.Umbraco.ContentGuard.WhereUsed.UmbracoContentCultureStateAccessor"/> discovers.
/// </summary>
public sealed class CrossRuntimeCultureApiPresenceTests
{
    [Theory]
    [InlineData("17.0.0")]
    [InlineData("18.1.1")]
    public void UmbracoCore_ExposesPublishedCultures_OnIContentGraph(string umbracoVersion)
    {
        var dll = $"/home/ubuntu/.nuget/packages/umbraco.cms.core/{umbracoVersion}/lib/net10.0/Umbraco.Core.dll";
        Assert.True(File.Exists(dll), $"Missing NuGet asset for Umbraco {umbracoVersion}: {dll}");

        var alc = new AssemblyLoadContext($"umbraco-{umbracoVersion}-{Guid.NewGuid():N}", isCollectible: true);
        try
        {
            var asm = alc.LoadFromAssemblyPath(dll);
            var contentType = asm.GetType("Umbraco.Cms.Core.Models.IContent");
            Assert.NotNull(contentType);

            var property = FindProperty(contentType!, "PublishedCultures");
            Assert.NotNull(property);
            Assert.NotNull(property!.GetMethod);

            var method = FindMethod(contentType!, "IsCulturePublished", ["System.String"]);
            Assert.NotNull(method);

            var available = FindProperty(contentType!, "AvailableCultures");
            Assert.NotNull(available);
            Assert.Equal("IContentBase", available!.DeclaringType?.Name);
        }
        finally
        {
            alc.Unload();
        }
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
