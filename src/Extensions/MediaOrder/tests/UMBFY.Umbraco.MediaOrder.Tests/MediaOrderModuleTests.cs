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
    public void OptionsValidator_RejectsInvalidConfiguration()
    {
        MediaOrderOptionsValidator validator = new();
        ValidateOptionsResult result = validator.Validate(
            MediaOrderOptions.SectionName,
            new MediaOrderOptions
            {
                DefaultSortField = "updateDate",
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
        Assert.Contains(MediaOrderSortField.FileSize, MediaOrderSortField.All);
        Assert.True(typeof(MediaOrderMediaListViewService).IsSealed);
        Assert.Contains(typeof(IMediaListViewService), typeof(MediaOrderMediaListViewService).GetInterfaces());
    }

    [Fact]
    public void FileSize_SortsNumericallySoMegabytesLeadOnDescending()
    {
        string[] storedAsText = ["999", "1000000", "50", "10485760"];
        IReadOnlyList<string> descending = MediaByteSize.Sort(storedAsText, value => value, descending: true);
        Assert.Equal(["10485760", "1000000", "999", "50"], descending);

        IReadOnlyList<string> ascending = MediaByteSize.Sort(storedAsText, value => value, descending: false);
        Assert.Equal(["50", "999", "1000000", "10485760"], ascending);
    }

    [Fact]
    public void FileSize_ParseTreatsMissingValuesAsLessThanAnyFile()
    {
        Assert.Equal(MediaByteSize.Missing, MediaByteSize.Parse(null));
        Assert.Equal(MediaByteSize.Missing, MediaByteSize.Parse(""));
        Assert.Equal(1_048_576, MediaByteSize.Parse("1048576"));
        Assert.Equal(512, MediaByteSize.Parse(512));
    }

    [Fact]
    public void Decorator_UsesGetByIdsCompatibleWithUmbraco17And18()
    {
        // Umbraco 18 removed IMediaService.GetById(Guid); GetByIds(IEnumerable<Guid>) remains on both.
        Assert.NotNull(typeof(IMediaService).GetMethod(nameof(IMediaService.GetByIds), [typeof(IEnumerable<Guid>)]));
        Assert.Null(
            typeof(MediaOrderMediaListViewService)
                .Assembly
                .GetTypes()
                .SelectMany(type => type.GetMethods(
                    System.Reflection.BindingFlags.Instance |
                    System.Reflection.BindingFlags.NonPublic |
                    System.Reflection.BindingFlags.Public |
                    System.Reflection.BindingFlags.DeclaredOnly))
                .FirstOrDefault(method =>
                    method.Name == "GetById" &&
                    method.GetParameters() is [{ ParameterType.Name: nameof(Guid) }]));
    }
}
