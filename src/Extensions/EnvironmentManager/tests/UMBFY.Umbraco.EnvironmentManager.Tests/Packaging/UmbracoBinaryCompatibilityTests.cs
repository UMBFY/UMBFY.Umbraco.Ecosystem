using System.Reflection;
using System.Reflection.Metadata.Ecma335;
using Xunit;

namespace UMBFY.Umbraco.EnvironmentManager.Tests.Packaging;

/// <summary>
/// The package compiles against Umbraco 17 and also runs on 18, which moved members to other interfaces. That compiles
/// and then throws <see cref="MissingMethodException"/> on a site, so every member the package uses is looked up in the
/// Umbraco these tests run on.
/// </summary>
public class UmbracoBinaryCompatibilityTests
{
    [Fact]
    public void Package_OnlyUsesMembersThisUmbracoHas()
    {
        Module module = typeof(EnvironmentManagerConstants).Module;

        // Stand-ins for the type parameters of the generic code around a member.
        Type[] any = Enumerable.Repeat(typeof(object), 16).ToArray();
        var missing = new List<string>();
        int found = 0;
        for (int row = 1; ; row++)
        {
            try
            {
                module.ResolveMember(MetadataTokens.GetToken(MetadataTokens.MemberReferenceHandle(row)), any, any);
                found++;
            }
            catch (ArgumentOutOfRangeException)
            {
                break;
            }
            catch (MissingMemberException exception)
            {
                missing.Add(exception.Message);
            }
            catch (TypeLoadException exception) when (exception.TypeName.StartsWith("Umbraco.", StringComparison.Ordinal))
            {
                missing.Add(exception.Message);
            }
            catch (Exception exception) when (exception is TypeLoadException or ArgumentException { InnerException: BadImageFormatException })
            {
                // The generic code around it does not take a stand-in; the member itself is there.
            }
        }

        Assert.True(found > 1000, $"Only {found} members were looked up.");
        Assert.Empty(missing);
    }
}
