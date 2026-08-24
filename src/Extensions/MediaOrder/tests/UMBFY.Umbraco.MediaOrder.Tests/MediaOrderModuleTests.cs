using Microsoft.Extensions.Options;
using UMBFY.Umbraco.MediaOrder.Composers;
using UMBFY.Umbraco.MediaOrder.Services;
using UMBFY.Umbraco.MediaOrder.ViewModels;
using Umbraco.Cms.Core.Composing;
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

    [Theory]
    [InlineData(MediaOrderSortField.Name, MediaOrderSortDirection.Ascending)]
    [InlineData(MediaOrderSortField.CreateDate, MediaOrderSortDirection.Descending)]
    [InlineData(MediaOrderSortField.FileSize, MediaOrderSortDirection.Descending)]
    public void SortFieldValidator_AllowsSupportedFields(string field, string direction)
    {
        Assert.True(MediaOrderSortField.IsAllowed(field));
        Assert.True(MediaOrderSortDirection.IsAllowed(direction));
    }
}
