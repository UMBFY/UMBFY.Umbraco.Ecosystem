using Microsoft.Extensions.Options;
using UMBFY.Umbraco.MediaOrder.Composers;
using UMBFY.Umbraco.MediaOrder.Services;
using UMBFY.Umbraco.MediaOrder.ViewModels;
using Umbraco.Cms.Core.Composing;
using Umbraco.Cms.Core.Services;
using Xunit;

namespace UMBFY.Umbraco.MediaOrder.Tests;

public sealed class MediaOrderModuleTests
{
    [Fact]
    public void Constants_UseStablePublicIdentity()
    {
        Assert.Equal("UMBFY.Umbraco.MediaOrder", MediaOrderConstants.PackageId);
        Assert.Equal("Media Order for Umbraco", MediaOrderConstants.PackageTitle);
        Assert.Equal("Umbfy.MediaOrder", MediaOrderConstants.AliasPrefix);
        Assert.Equal("/App_Plugins/UMBFY.MediaOrder/", MediaOrderConstants.StaticAssetsPath);
        Assert.Equal("Umb.Collection.Media", MediaOrderConstants.MediaCollectionAlias);
    }

    [Fact]
    public void Module_ExposesTheSameIdentityAsConstants()
    {
        IMediaOrderModule module = new MediaOrderModule();
        Assert.Equal(MediaOrderConstants.PackageId, module.PackageId);
        Assert.Equal(MediaOrderConstants.AliasPrefix, module.AliasPrefix);
        Assert.Equal(MediaOrderConstants.StaticAssetsPath, module.StaticAssetsPath);
    }

    [Fact]
    public void Composer_ImplementsUmbracoComposerContract()
    {
        Assert.Contains(typeof(IComposer), typeof(MediaOrderComposer).GetInterfaces());
        Assert.True(typeof(MediaOrderComposer).IsSealed);
        Assert.NotNull(typeof(MediaOrderComposer).GetMethod(nameof(IComposer.Compose)));
    }

    [Fact]
    public void Package_IsFree_AndNeverAsksForALicence()
    {
        // Media Order installs the Hub (ADR-0005) but is free: no code in it may depend on a licence contract.
        System.Reflection.Assembly assembly = typeof(MediaOrderConstants).Assembly;
        const System.Reflection.BindingFlags all = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Static
            | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.DeclaredOnly;
        IEnumerable<Type> used = assembly.GetTypes().SelectMany(type => type.GetInterfaces()
            .Concat(type.GetFields(all).Select(f => f.FieldType))
            .Concat(type.GetConstructors(all).SelectMany(c => c.GetParameters()).Select(p => p.ParameterType))
            .Concat(type.GetMethods(all).SelectMany(m => m.GetParameters()).Select(p => p.ParameterType)));

        Assert.DoesNotContain(used, type => type.FullName?.Contains("Licen", StringComparison.OrdinalIgnoreCase) == true);
    }

    [Fact]
    public void OptionsValidator_RejectsInvalidConfiguration()
    {
        MediaOrderOptionsValidator validator = new();
        ValidateOptionsResult result = validator.Validate(
            MediaOrderOptions.SectionName,
            new MediaOrderOptions
            {
                DefaultSortField = "notARealField",
                DefaultSortDirection = "sideways",
                MaxPageSize = 500,
            });

        Assert.False(result.Succeeded);
        Assert.NotNull(result.FailureMessage);
        Assert.Contains("DefaultSortField", result.FailureMessage, StringComparison.Ordinal);
        Assert.Contains("DefaultSortDirection", result.FailureMessage, StringComparison.Ordinal);
        Assert.Contains("MaxPageSize", result.FailureMessage, StringComparison.Ordinal);
    }

    [Fact]
    public void ConfigurationService_ExposesAllowedSortOptions()
    {
        MediaOrderConfigurationService service = new(Options.Create(new MediaOrderOptions()));
        MediaOrderConfigurationResponse configuration = service.GetConfiguration();

        Assert.Equal(MediaOrderSortField.CreateDate, configuration.DefaultSortField);
        Assert.Equal(MediaOrderSortDirection.Descending, configuration.DefaultSortDirection);
        Assert.True(configuration.RememberUserChoice);
        Assert.Equal(
            MediaOrderSortField.All,
            configuration.SortOptions.Select(option => option.Field).ToArray());
    }

    [Fact]
    public void ExtendedSortFields_AreWhitelistedForDecorator()
    {
        Assert.Contains(MediaOrderSortField.Name, MediaOrderSortField.All);
        Assert.Contains(MediaOrderSortField.CreateDate, MediaOrderSortField.All);
        Assert.Contains(MediaOrderSortField.UpdateDate, MediaOrderSortField.All);
        Assert.Contains(MediaOrderSortField.FileSize, MediaOrderSortField.All);
        Assert.Contains(MediaOrderSortField.Width, MediaOrderSortField.IndexBacked);
        Assert.True(typeof(MediaOrderMediaListViewService).IsSealed);
        Assert.Contains(typeof(IMediaListViewService), typeof(MediaOrderMediaListViewService).GetInterfaces());
    }

    [Fact]
    public void PackageMigrationPlan_IsPackageScoped()
    {
        var plan = new Persistence.MediaOrderPackageMigrationPlan();
        Assert.Equal(MediaOrderConstants.PackageId, plan.PackageId);
    }

    [Fact]
    public void Decorator_UsesGetByIdsCompatibleWithUmbraco17And18()
    {
        // Umbraco 18 removed IMediaService.GetById(Guid); GetByIds(IEnumerable<Guid>) remains on both.
        // Inspect only the decorator type — avoid Assembly.GetTypes() which materializes API controllers
        // and can fail when Management API assemblies are not loaded in the test host.
        Assert.NotNull(typeof(IMediaService).GetMethod(nameof(IMediaService.GetByIds), [typeof(IEnumerable<Guid>)]));
        Assert.Null(
            typeof(MediaOrderMediaListViewService)
                .GetMethods(
                    System.Reflection.BindingFlags.Instance |
                    System.Reflection.BindingFlags.NonPublic |
                    System.Reflection.BindingFlags.Public |
                    System.Reflection.BindingFlags.DeclaredOnly)
                .FirstOrDefault(method =>
                    method.Name == "GetById" &&
                    method.GetParameters() is [{ ParameterType.Name: nameof(Guid) }]));
    }
}
