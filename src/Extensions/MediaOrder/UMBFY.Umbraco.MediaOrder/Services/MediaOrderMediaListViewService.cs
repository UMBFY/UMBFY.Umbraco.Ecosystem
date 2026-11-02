using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Models.Membership;
using Umbraco.Cms.Core.Persistence.Querying;
using Umbraco.Cms.Core.PropertyEditors;
using Umbraco.Cms.Core.Services;
using Umbraco.Cms.Core.Services.AuthorizationStatus;
using Umbraco.Cms.Core.Services.OperationStatus;
using Umbraco.Cms.Infrastructure.Persistence;

namespace UMBFY.Umbraco.MediaOrder.Services;

/// <summary>
/// Decorates the native media list-view service so name/createDate/umbracoBytes sorting
/// works without mutating ListView includeProperties (visible columns).
/// Name is included so Media Picker (which is not a List View data type) can still sort.
/// </summary>
public sealed class MediaOrderMediaListViewService : IMediaListViewService
{
    private static readonly HashSet<string> ExtendedOrderByFields = new(StringComparer.OrdinalIgnoreCase)
    {
        MediaOrderSortField.Name,
        MediaOrderSortField.CreateDate,
        MediaOrderSortField.FileSize,
    };

    private readonly IMediaListViewService _inner;
    private readonly IMediaService _mediaService;
    private readonly IMediaPermissionService _mediaPermissionService;
    private readonly IDataTypeService _dataTypeService;
    private readonly ISqlContext _sqlContext;
    private readonly MediaOrderOptions _options;
    private readonly ILogger<MediaOrderMediaListViewService> _logger;

    public MediaOrderMediaListViewService(
        IMediaListViewService inner,
        IMediaService mediaService,
        IMediaPermissionService mediaPermissionService,
        IDataTypeService dataTypeService,
        ISqlContext sqlContext,
        IOptions<MediaOrderOptions> options,
        ILogger<MediaOrderMediaListViewService> logger)
    {
        _inner = inner;
        _mediaService = mediaService;
        _mediaPermissionService = mediaPermissionService;
        _dataTypeService = dataTypeService;
        _sqlContext = sqlContext;
        _options = options.Value;
        _logger = logger;
    }

    public async Task<Attempt<ListViewPagedModel<IMedia>?, ContentCollectionOperationStatus>> GetListViewItemsByKeyAsync(
        IUser user,
        Guid? key,
        Guid? dataTypeKey,
        string orderBy,
        Direction orderDirection,
        string? filter,
        int skip,
        int take)
    {
        if (!ExtendedOrderByFields.Contains(orderBy))
        {
            Attempt<ListViewPagedModel<IMedia>?, ContentCollectionOperationStatus> nativeResult = await _inner.GetListViewItemsByKeyAsync(
                user,
                key,
                dataTypeKey,
                orderBy,
                orderDirection,
                filter,
                skip,
                take);

            return nativeResult.Success
                ? Attempt.SucceedWithStatus<ListViewPagedModel<IMedia>?, ContentCollectionOperationStatus>(
                    nativeResult.Status,
                    EnsureUmbracoBytesIncluded(nativeResult.Result))
                : nativeResult;
        }

        if (orderDirection is not (Direction.Ascending or Direction.Descending))
        {
            return Attempt.FailWithStatus<ListViewPagedModel<IMedia>?, ContentCollectionOperationStatus>(
                ContentCollectionOperationStatus.OrderByNotPartOfCollectionConfiguration,
                null);
        }

        take = Math.Clamp(take <= 0 ? _options.MaxPageSize : take, 1, _options.MaxPageSize);
        skip = Math.Max(0, skip);

        MediaAuthorizationStatus authorization = key.HasValue
            ? await _mediaPermissionService.AuthorizeAccessAsync(user, key.Value)
            : await _mediaPermissionService.AuthorizeRootAccessAsync(user);

        if (authorization != MediaAuthorizationStatus.Success)
        {
            _logger.LogDebug(
                "MediaOrder denied list access for user {UserKey} with status {Status}",
                user.Key,
                authorization);
            return Attempt.FailWithStatus<ListViewPagedModel<IMedia>?, ContentCollectionOperationStatus>(
                ContentCollectionOperationStatus.ContentNotFound,
                null);
        }

        int parentId = Constants.System.Root;
        if (key.HasValue)
        {
            // IMediaService.GetById(Guid) exists on 17.x but was removed in 18.x.
            // GetByIds(Guid) is available on both (same path native MediaListViewService uses via IContentServiceBase).
            IMedia? parent = _mediaService.GetByIds([key.Value]).FirstOrDefault();
            if (parent is null)
            {
                return Attempt.FailWithStatus<ListViewPagedModel<IMedia>?, ContentCollectionOperationStatus>(
                    ContentCollectionOperationStatus.ContentNotFound,
                    null);
            }

            parentId = parent.Id;
        }

        ListViewConfiguration listViewConfiguration = EnsureUmbracoBytesIncludeProperty(
            await ResolveListViewConfigurationAsync(dataTypeKey));
        IQuery<IMedia>? query = BuildNameFilter(filter);

        IEnumerable<IMedia> items;
        long totalRecords;
        if (orderBy.Equals(MediaOrderSortField.FileSize, StringComparison.OrdinalIgnoreCase))
        {
            items = GetChildrenOrderedByFileSize(
                parentId,
                query,
                orderDirection,
                skip,
                take,
                out totalRecords);
        }
        else
        {
            Ordering ordering = Ordering.By(orderBy, orderDirection, culture: null, isCustomField: false);
            long pageIndex = take == 0 ? 0 : skip / take;
            items = _mediaService.GetPagedChildren(
                parentId,
                pageIndex,
                take,
                out totalRecords,
                query,
                ordering);
        }

        // Per-item auth keeps compatibility with Umbraco 17.0.0 (no FilterAuthorizedAccessAsync).
        List<IMedia> authorized = [];
        foreach (IMedia media in items)
        {
            MediaAuthorizationStatus itemAuthorization =
                await _mediaPermissionService.AuthorizeAccessAsync(user, media.Key);
            if (itemAuthorization == MediaAuthorizationStatus.Success)
            {
                authorized.Add(media);
            }
        }

        return Attempt.SucceedWithStatus<ListViewPagedModel<IMedia>?, ContentCollectionOperationStatus>(
            ContentCollectionOperationStatus.Success,
            new ListViewPagedModel<IMedia>
            {
                Items = new PagedModel<IMedia>
                {
                    Items = authorized,
                    Total = totalRecords,
                },
                ListViewConfiguration = listViewConfiguration,
            });
    }

    private IEnumerable<IMedia> GetChildrenOrderedByFileSize(
        int parentId,
        IQuery<IMedia>? query,
        Direction orderDirection,
        int skip,
        int take,
        out long totalRecords)
    {
        // umbracoBytes is an Umbraco.Label value. It represents a byte count but is persisted as text,
        // so native custom-property ordering is lexicographic (e.g. 100000 sorts before 9000).
        // Read the raw byte values, sort numerically, then apply paging so ordering is correct globally.
        int batchSize = Math.Max(1, _options.MaxPageSize);
        List<IMedia> allItems = [];
        totalRecords = 0;
        long pageIndex = 0;

        while (true)
        {
            IMedia[] batch = _mediaService.GetPagedChildren(
                    parentId,
                    pageIndex,
                    batchSize,
                    out long reportedTotal,
                    query,
                    Ordering.By(MediaOrderSortField.Name, Direction.Ascending, culture: null, isCustomField: false))
                .ToArray();

            if (pageIndex == 0)
            {
                totalRecords = reportedTotal;
            }

            if (batch.Length == 0)
            {
                break;
            }

            allItems.AddRange(batch);
            if (allItems.Count >= totalRecords)
            {
                break;
            }

            pageIndex++;
        }

        allItems.Sort((left, right) =>
        {
            long? leftBytes = MediaFileSizeSort.ParseBytes(left.GetValue(MediaOrderSortField.FileSize));
            long? rightBytes = MediaFileSizeSort.ParseBytes(right.GetValue(MediaOrderSortField.FileSize));
            int sizeComparison = MediaFileSizeSort.CompareBytes(leftBytes, rightBytes, orderDirection);
            if (sizeComparison != 0)
            {
                return sizeComparison;
            }

            int nameComparison = StringComparer.OrdinalIgnoreCase.Compare(left.Name, right.Name);
            return nameComparison != 0 ? nameComparison : left.Id.CompareTo(right.Id);
        });

        return allItems.Skip(skip).Take(take).ToArray();
    }

    private IQuery<IMedia>? BuildNameFilter(string? filter)
    {
        if (string.IsNullOrWhiteSpace(filter))
        {
            return null;
        }

        string term = filter.Trim();
        return _sqlContext.Query<IMedia>().Where(media => media.Name != null && media.Name.Contains(term));
    }

    private async Task<ListViewConfiguration> ResolveListViewConfigurationAsync(Guid? dataTypeKey)
    {
        Guid key = dataTypeKey ?? Constants.DataTypes.Guids.ListViewMediaGuid;
        IDataType? dataType = await _dataTypeService.GetAsync(key);
        return dataType?.ConfigurationObject as ListViewConfiguration ?? new ListViewConfiguration();
    }

    private ListViewPagedModel<IMedia>? EnsureUmbracoBytesIncluded(ListViewPagedModel<IMedia>? model)
    {
        if (model?.ListViewConfiguration is null)
        {
            return model;
        }

        return new ListViewPagedModel<IMedia>
        {
            Items = model.Items,
            ListViewConfiguration = EnsureUmbracoBytesIncludeProperty(model.ListViewConfiguration)
        };
    }

    private static ListViewConfiguration EnsureUmbracoBytesIncludeProperty(ListViewConfiguration configuration)
    {
        ListViewConfiguration.Property[] includeProperties = configuration.IncludeProperties?.ToArray() ?? [];
        ListViewConfiguration clone = new()
        {
            IncludeProperties = includeProperties
        };

        bool alreadyIncluded = includeProperties.Any(property =>
            string.Equals(property.Alias, MediaOrderSortField.FileSize, StringComparison.OrdinalIgnoreCase));

        if (!alreadyIncluded)
        {
            clone.IncludeProperties = includeProperties
                .Append(new ListViewConfiguration.Property
            {
                Alias = MediaOrderSortField.FileSize,
                IsSystem = false
            })
                .ToArray();
        }

        return clone;
    }
}

internal static class MediaOrderServiceCollectionExtensions
{
    public static void DecorateMediaListViewService(this IServiceCollection services)
    {
        ServiceDescriptor? descriptor = services.LastOrDefault(service => service.ServiceType == typeof(IMediaListViewService));
        if (descriptor is null)
        {
            throw new InvalidOperationException("IMediaListViewService is not registered.");
        }

        services.Remove(descriptor);
        services.Add(new ServiceDescriptor(
            typeof(IMediaListViewService),
            serviceProvider =>
            {
                IMediaListViewService inner = CreateInner(serviceProvider, descriptor);
                return ActivatorUtilities.CreateInstance<MediaOrderMediaListViewService>(serviceProvider, inner);
            },
            descriptor.Lifetime));
    }

    private static IMediaListViewService CreateInner(IServiceProvider serviceProvider, ServiceDescriptor descriptor)
    {
        if (descriptor.ImplementationInstance is IMediaListViewService instance)
        {
            return instance;
        }

        if (descriptor.ImplementationFactory is not null)
        {
            return (IMediaListViewService)descriptor.ImplementationFactory(serviceProvider);
        }

        if (descriptor.ImplementationType is null)
        {
            throw new InvalidOperationException("Unable to construct the inner IMediaListViewService.");
        }

        return (IMediaListViewService)ActivatorUtilities.CreateInstance(serviceProvider, descriptor.ImplementationType);
    }
}
