using System.Text.Json.Nodes;
using UMBFY.Umbraco.StarterKit.PropertyEditors;
using Umbraco.Cms.Core.Models.PublishedContent;
using Umbraco.Cms.Core.PropertyEditors;
using Umbraco.Cms.Core.PropertyEditors.DeliveryApi;

namespace UMBFY.Umbraco.StarterKit.SiteBuilder.Marketing;

/// <summary>
/// The newsletter connection holds an API key and a signing secret. Umbraco's own JSON converter hands the stored
/// value to the Delivery API as it is, which anyone may call when a site switches that API on. This converter keeps
/// the value for the server and gives the Delivery API nothing.
/// </summary>
public sealed class NewsletterTargetValueConverter : PropertyValueConverterBase, IDeliveryApiPropertyValueConverter
{
    public override bool IsConverter(IPublishedPropertyType propertyType) =>
        string.Equals(propertyType.EditorUiAlias, PropertyEditorCatalog.NewsletterTarget, StringComparison.Ordinal);

    public override Type GetPropertyValueType(IPublishedPropertyType propertyType) => typeof(string);

    public override PropertyCacheLevel GetPropertyCacheLevel(IPublishedPropertyType propertyType) => PropertyCacheLevel.Element;

    public override object? ConvertSourceToIntermediate(IPublishedElement owner, IPublishedPropertyType propertyType, object? source, bool preview) =>
        source switch
        {
            null => null,
            string text => text,
            JsonNode node => node.ToJsonString(),
            _ => source.ToString(),
        };

    public PropertyCacheLevel GetDeliveryApiPropertyCacheLevel(IPublishedPropertyType propertyType) => PropertyCacheLevel.Element;

    public Type GetDeliveryApiPropertyValueType(IPublishedPropertyType propertyType) => typeof(string);

    public object? ConvertIntermediateToDeliveryApiObject(
        IPublishedElement owner,
        IPublishedPropertyType propertyType,
        PropertyCacheLevel referenceCacheLevel,
        object? inter,
        bool preview,
        bool expanding) => null;
}
