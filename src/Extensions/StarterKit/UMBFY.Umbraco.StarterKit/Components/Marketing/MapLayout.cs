using System.Globalization;

namespace UMBFY.Umbraco.StarterKit.Components.Marketing;

/// <summary>A validated point on the map (WGS84 degrees).</summary>
public readonly record struct MapPoint(double Latitude, double Longitude)
{
    public string Text => Latitude.ToString("0.######", CultureInfo.InvariantCulture) + "," + Longitude.ToString("0.######", CultureInfo.InvariantCulture);
}

/// <summary>
/// Map &amp; Location (0.96): styles, the settings' fixed choices and the provider URLs. Every URL is built here from
/// validated numbers and an encoded address, never from text an editor typed as a URL, and only for the two
/// providers below.
/// </summary>
public static class MapLayout
{
    public static readonly IReadOnlyList<string> Variants = ["split", "split-reverse", "banner", "overlay", "stacked", "map-only"];

    public static readonly IReadOnlyList<string> Providers = ["openstreetmap", "google"];

    public static readonly IReadOnlyList<string> Zooms = ["street", "neighbourhood", "city", "region"];

    public static readonly IReadOnlyList<string> Heights = ["short", "medium", "tall"];

    public static readonly IReadOnlyList<string> Loads = ["click", "auto"];

    /// <summary>The style id for a stored value or display name; unknown values give the default (Map Beside Details).</summary>
    public static string Normalize(string? variant)
    {
        string id = LayoutIds.Slug(variant);
        return id switch
        {
            "map-beside-details" or "beside" or "side-by-side" => "split",
            "details-beside-map" or "map-first" => "split-reverse",
            "map-banner" or "full-width" or "full-width-map" => "banner",
            "map-with-card" or "card" or "card-over-map" => "overlay",
            "map-above-details" or "stacked-details" => "stacked",
            "map" or "only" => "map-only",
            _ when Variants.Contains(id) => id,
            _ => "split",
        };
    }

    /// <summary>True for the styles that show the address card (all but Map Only).</summary>
    public static bool ShowsDetails(string variant) => variant != "map-only";

    public static string Provider(string? value) => Pick(Providers, value, "openstreetmap", ("osm", "openstreetmap"), ("google-maps", "google"));

    public static string Zoom(string? value) => Pick(Zooms, value, "neighbourhood", ("neighborhood", "neighbourhood"));

    public static string Height(string? value) => Pick(Heights, value, "medium");

    public static string Load(string? value) => Pick(Loads, value, "click", ("click-to-load", "click"), ("automatically", "auto"), ("load-automatically", "auto"));

    /// <summary>The map zoom level (OpenStreetMap / Google scale) for a zoom choice.</summary>
    public static int ZoomLevel(string zoom) => zoom switch
    {
        "street" => 17,
        "city" => 13,
        "region" => 10,
        _ => 15,
    };

    public static string ProviderName(string provider) => provider == "google" ? "Google Maps" : "OpenStreetMap";

    /// <summary>
    /// Coordinates typed as "latitude, longitude" (decimal degrees, e.g. "51.9225, 4.47917", as Google Maps and
    /// OpenStreetMap copy them). Anything else, or values outside the globe, gives null.
    /// </summary>
    public static MapPoint? ParsePoint(string? value)
    {
        if (string.IsNullOrWhiteSpace(value) || value.Length > 64)
        {
            return null;
        }

        string[] parts = value.Split([',', ';', ' '], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (parts.Length != 2
            || !double.TryParse(parts[0], NumberStyles.Float, CultureInfo.InvariantCulture, out double lat)
            || !double.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out double lon)
            || double.IsNaN(lat) || double.IsNaN(lon) || lat is < -90 or > 90 || lon is < -180 or > 180)
        {
            return null;
        }

        return new MapPoint(Math.Round(lat, 6), Math.Round(lon, 6));
    }

    /// <summary>The address as one line ("Harbour Street 12, Rotterdam") for searches; null without an address.</summary>
    public static string? AddressQuery(IReadOnlyList<string> address) =>
        address.Count == 0 ? null : string.Join(", ", address.Select(l => l.Trim()).Where(l => l.Length > 0));

    /// <summary>
    /// The iframe address, or null when the map cannot be shown: OpenStreetMap needs coordinates, Google takes
    /// coordinates or the address.
    /// </summary>
    public static string? EmbedUrl(string provider, MapPoint? point, string? address, string zoom, string? language = null)
    {
        int level = ZoomLevel(zoom);
        if (provider == "google")
        {
            string? query = point?.Text ?? address;
            if (string.IsNullOrWhiteSpace(query))
            {
                return null;
            }

            string hl = Language(language) is { } lang ? "&hl=" + lang : string.Empty;
            return "https://maps.google.com/maps?q=" + Uri.EscapeDataString(query) + "&z=" + level.ToString(CultureInfo.InvariantCulture) + hl + "&output=embed";
        }

        if (point is not { } p)
        {
            return null;
        }

        // The embed takes a bounding box: about 800 × 450 map pixels around the point at this zoom.
        double degreesPerPixel = 360d / (256d * Math.Pow(2, level));
        double halfLon = 400 * degreesPerPixel;
        double halfLat = 225 * degreesPerPixel * Math.Cos(p.Latitude * Math.PI / 180);
        string bbox = string.Join(
            ",",
            new[] { p.Longitude - halfLon, p.Latitude - halfLat, p.Longitude + halfLon, p.Latitude + halfLat }
                .Select(d => Math.Round(d, 6).ToString("0.######", CultureInfo.InvariantCulture)));
        return "https://www.openstreetmap.org/export/embed.html?bbox=" + Uri.EscapeDataString(bbox) + "&layer=mapnik&marker=" + Uri.EscapeDataString(p.Text);
    }

    /// <summary>A link that opens the place in the provider's own site (also the fallback before the map loads).</summary>
    public static string? OpenUrl(string provider, MapPoint? point, string? address, string zoom)
    {
        if (provider == "google")
        {
            string? query = point?.Text ?? address;
            return string.IsNullOrWhiteSpace(query) ? null : "https://www.google.com/maps/search/?api=1&query=" + Uri.EscapeDataString(query);
        }

        if (point is { } p)
        {
            string lat = p.Latitude.ToString("0.######", CultureInfo.InvariantCulture);
            string lon = p.Longitude.ToString("0.######", CultureInfo.InvariantCulture);
            return "https://www.openstreetmap.org/?mlat=" + lat + "&mlon=" + lon + "#map=" + ZoomLevel(zoom).ToString(CultureInfo.InvariantCulture) + "/" + lat + "/" + lon;
        }

        return string.IsNullOrWhiteSpace(address) ? null : "https://www.openstreetmap.org/search?query=" + Uri.EscapeDataString(address);
    }

    /// <summary>Route planner to the place in the provider's site; null without coordinates or an address.</summary>
    public static string? DirectionsUrl(string provider, MapPoint? point, string? address)
    {
        if (provider == "google")
        {
            string? destination = point?.Text ?? address;
            return string.IsNullOrWhiteSpace(destination) ? null : "https://www.google.com/maps/dir/?api=1&destination=" + Uri.EscapeDataString(destination);
        }

        return point is { } p
            ? "https://www.openstreetmap.org/directions?to=" + Uri.EscapeDataString(p.Text)
            : string.IsNullOrWhiteSpace(address) ? null : "https://www.openstreetmap.org/search?query=" + Uri.EscapeDataString(address);
    }

    /// <summary>The hosts the map frames load from (for a site's Content Security Policy: frame-src).</summary>
    public static readonly IReadOnlyList<string> FrameHosts = ["https://www.openstreetmap.org", "https://maps.google.com", "https://www.google.com"];

    private static string? Language(string? culture)
    {
        if (string.IsNullOrWhiteSpace(culture))
        {
            return null;
        }

        string two = culture.Split('-')[0];
        return two.Length is 2 or 3 && two.All(char.IsAsciiLetter) ? two.ToLowerInvariant() : null;
    }

    private static string Pick(IReadOnlyList<string> allowed, string? value, string fallback, params (string Alias, string Id)[] aliases)
    {
        string id = LayoutIds.Slug(value);
        foreach ((string alias, string target) in aliases)
        {
            if (id == alias)
            {
                return target;
            }
        }

        return allowed.Contains(id) ? id : fallback;
    }
}
