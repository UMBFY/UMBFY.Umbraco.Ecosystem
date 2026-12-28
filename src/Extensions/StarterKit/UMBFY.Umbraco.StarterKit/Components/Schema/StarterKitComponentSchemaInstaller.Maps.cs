using UMBFY.Umbraco.StarterKit.SiteBuilder;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Models;

namespace UMBFY.Umbraco.StarterKit.Components.Schema;

/// <summary>
/// 0.96 Map &amp; Location: the map's choices (provider, zoom, height, loading), its Directions switch and Buttons.
/// The element pair itself is created with the other marketing components, so it gets the shared heading and chrome.
/// </summary>
public sealed partial class StarterKitComponentSchemaInstaller
{
    internal const string MapLocationNameHelp = "Optional, e.g. \"Harbor Physio Rotterdam\". Shown above the address and used as the map's name for screen readers.";

    internal const string MapAddressHelp = "One line per row, e.g. street, postcode and city. Google Maps can find the place from the address alone.";

    internal const string MapCoordinatesHelp =
        "Latitude, longitude in decimal degrees, e.g. \"51.9225, 4.47917\". In Google Maps, right-click the place and click the numbers to copy them. " +
        "OpenStreetMap needs coordinates; Google uses them before the address.";

    internal const string MapHoursHelp = "Optional. One line per row, e.g. \"Mon–Fri 08:00–20:00\".";

    internal const string MapDirectionsHelp = "Show a Get directions button that opens the route planner of the chosen map provider.";

    internal const string MapButtonsHelp = "Under the details, e.g. \"Book an appointment\".";

    internal const string MapProviderItems = "openstreetmap|OpenStreetMap,google|Google Maps";

    internal const string MapProviderHelp =
        "OpenStreetMap (default) needs Coordinates and sets no tracking cookies. Google Maps can also find the place from the Address.";

    internal const string MapZoomItems = "street|Street,neighbourhood|Neighbourhood,city|City,region|Region";

    internal const string MapHeightItems = "short|Short,medium|Medium,tall|Tall";

    internal const string MapLoadItems = "click|Click to load,auto|Load automatically";

    internal const string MapLoadHelp =
        "Click to load (default): nothing is requested from the map provider until the visitor presses Show map, which keeps " +
        "the page fast and needs no cookie consent. Load automatically shows the map straight away.";

    private async Task EnsureMapFieldsAsync(
        StarterKitDataTypeSet dts,
        IDataType buttonGroup,
        List<string> created,
        List<string> skipped,
        CancellationToken cancellationToken)
    {
        _ = dts;
        if (_contentTypes.Get(ComponentSchemaAliases.MapContentKey) is { } map)
        {
            // Directions are on unless an editor turns them off (also for blocks created before the switch existed).
            IDataType toggleOn = await _siteDataTypes.EnsureConfiguredEditorAsync(
                    SiteBuilderAliases.ToggleOnDataTypeKey, "UMBFY - Toggle (on by default)", Constants.PropertyEditors.Aliases.Boolean,
                    StarterKitDataTypeCatalog.ToggleUiAlias, SchemaFolderCatalog.DtContentKey, ValueStorageType.Integer,
                    new Dictionary<string, object> { ["default"] = true },
                    created, skipped, cancellationToken)
                .ConfigureAwait(false);
            await EnsureMissingPropertiesAsync(
                    map,
                    [
                        Prop("showDirections", "Get Directions Button", toggleOn, "location", "Location", 6, MapDirectionsHelp),
                        Prop("buttons", "Buttons", buttonGroup, "content", "Content", 2, MapButtonsHelp),
                    ],
                    cancellationToken)
                .ConfigureAwait(false);
        }

        if (_contentTypes.Get(ComponentSchemaAliases.MapSettingsKey) is { } settings)
        {
            IDataType provider = await ChoiceAsync(
                    SiteBuilderAliases.MapProviderDataTypeKey, "UMBFY - Map Provider", SchemaFolderCatalog.DtThemeAppearanceKey, MapProviderItems, false, created, skipped, cancellationToken)
                .ConfigureAwait(false);
            IDataType zoom = await ChoiceAsync(
                    SiteBuilderAliases.MapZoomDataTypeKey, "UMBFY - Map Zoom", SchemaFolderCatalog.DtThemeAppearanceKey, MapZoomItems, false, created, skipped, cancellationToken)
                .ConfigureAwait(false);
            IDataType height = await ChoiceAsync(
                    SiteBuilderAliases.MapHeightDataTypeKey, "UMBFY - Map Height", SchemaFolderCatalog.DtThemeAppearanceKey, MapHeightItems, false, created, skipped, cancellationToken)
                .ConfigureAwait(false);
            IDataType load = await ChoiceAsync(
                    SiteBuilderAliases.MapLoadDataTypeKey, "UMBFY - Map Loading", SchemaFolderCatalog.DtThemeAppearanceKey, MapLoadItems, false, created, skipped, cancellationToken)
                .ConfigureAwait(false);
            await EnsureMissingPropertiesAsync(
                    settings,
                    [
                        Prop("mapProvider", "Map Provider", provider, "appearance", "Design", 6, MapProviderHelp),
                        Prop("mapZoom", "Zoom", zoom, "appearance", "Design", 7, "How close the map starts: Street, Neighbourhood (default), City or Region."),
                        Prop("mapHeight", "Map Height", height, "appearance", "Design", 8, "Short, Medium (default) or Tall. Phones use a little less."),
                        Prop("mapLoad", "Loading", load, "appearance", "Design", 9, MapLoadHelp),
                    ],
                    cancellationToken)
                .ConfigureAwait(false);
        }
    }
}
