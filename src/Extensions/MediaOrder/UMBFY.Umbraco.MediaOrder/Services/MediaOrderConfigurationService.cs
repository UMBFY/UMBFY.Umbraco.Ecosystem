using Microsoft.Extensions.Options;
using UMBFY.Umbraco.MediaOrder.ViewModels;

namespace UMBFY.Umbraco.MediaOrder.Services;

public interface IMediaOrderConfigurationService
{
    MediaOrderConfigurationResponse GetConfiguration();
}

public sealed class MediaOrderConfigurationService : IMediaOrderConfigurationService
{
    private readonly MediaOrderOptions _options;

    public MediaOrderConfigurationService(IOptions<MediaOrderOptions> options) =>
        _options = options.Value;

    public MediaOrderConfigurationResponse GetConfiguration() =>
        new()
        {
            DefaultSortField = MediaOrderSortField.IsAllowed(_options.DefaultSortField)
                ? _options.DefaultSortField
                : MediaOrderSortField.CreateDate,
            DefaultSortDirection = MediaOrderSortDirection.IsAllowed(_options.DefaultSortDirection)
                ? _options.DefaultSortDirection
                : MediaOrderSortDirection.Descending,
            RememberUserChoice = _options.RememberUserChoice,
            SortOptions =
            [
                new MediaOrderSortOptionResponse
                {
                    Field = MediaOrderSortField.Name,
                    Label = "Name",
                    DefaultDirection = MediaOrderSortDirection.Ascending,
                },
                new MediaOrderSortOptionResponse
                {
                    Field = MediaOrderSortField.CreateDate,
                    Label = "Upload Date",
                    DefaultDirection = MediaOrderSortDirection.Descending,
                },
                new MediaOrderSortOptionResponse
                {
                    Field = MediaOrderSortField.FileSize,
                    Label = "File Size",
                    DefaultDirection = MediaOrderSortDirection.Descending,
                },
            ],
        };
}
