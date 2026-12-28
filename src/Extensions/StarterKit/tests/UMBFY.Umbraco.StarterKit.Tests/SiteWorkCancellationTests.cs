using System.Reflection;
using UMBFY.Umbraco.StarterKit.Api;
using Xunit;

namespace UMBFY.Umbraco.StarterKit.Tests;

/// <summary>
/// A backoffice request that changes the site (schema upgrade, new or cloned website, showcase) must not be
/// stopped by the browser: closing the tab or a client timeout cancelled "Run upgrade" halfway
/// (OperationCanceledException in TryMoveAsync, the site left upgrade-pending). These actions take no request
/// token; they run on the application-stopping token instead.
/// </summary>
public sealed class SiteWorkCancellationTests
{
    [Theory]
    [InlineData(nameof(StarterSitesController.Create))]
    [InlineData(nameof(StarterSitesController.Clone))]
    [InlineData(nameof(StarterSitesController.InstallShowcase))]
    [InlineData(nameof(StarterSitesController.RemoveShowcase))]
    [InlineData(nameof(StarterSitesController.RunSchemaUpgrade))]
    public void SiteChangingActions_AreNotBoundToTheRequest(string action)
    {
        MethodInfo method = typeof(StarterSitesController).GetMethod(action)!;

        Assert.DoesNotContain(method.GetParameters(), p => p.ParameterType == typeof(CancellationToken));
    }
}
