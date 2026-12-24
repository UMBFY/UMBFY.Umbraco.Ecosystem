using System.Text.RegularExpressions;

namespace UMBFY.Umbraco.StarterKit.Components;

/// <summary>
/// 0.104 (#438): a layout a site or a package of its own adds to a packaged component. The id is namespaced —
/// <c>vendor.name</c> — so two developers can add a "split" layout to the same component without either losing;
/// the vendor also names the folder its Razor partial lives in, which keeps customer files apart from the ones
/// the package deploys and overwrites.
/// </summary>
/// <param name="ComponentId">The packaged component this layout belongs to, e.g. <c>umbfy.component.hero</c>.</param>
/// <param name="Id">The namespaced layout id, e.g. <c>acme.split-hero</c>.</param>
/// <param name="Name">What an editor sees in the style picker.</param>
/// <param name="Description">One line under the name in the picker.</param>
/// <param name="AssetDependencies">
/// Logical stylesheet keys the layout needs, added to the component's own. Deduplicated at render time.
/// </param>
/// <param name="Stylesheet">
/// A stylesheet of the layout's own, as an app-rooted path under <c>/App_Plugins/</c>, e.g.
/// <c>/App_Plugins/Acme/acme-hero.css</c>. It is linked in the head of a page that actually renders the layout,
/// once however many blocks use it, after the theme stylesheet so it can override theme defaults. The file is the
/// developer's to deploy and to version (a query string is kept as written); the package never writes it.
/// </param>
public sealed record CustomComponentVariant(
    string ComponentId,
    string Id,
    string Name,
    string Description = "",
    IReadOnlyList<string>? AssetDependencies = null,
    string? Stylesheet = null)
{
    /// <summary>The vendor part of the id: the folder its partial lives in.</summary>
    public string Vendor => Id[..Id.IndexOf('.', StringComparison.Ordinal)];

    /// <summary>The layout part of the id: the file name of its partial.</summary>
    public string LayoutName => Id[(Id.IndexOf('.', StringComparison.Ordinal) + 1)..];
}

/// <summary>
/// 0.104 (#438): supplies custom layouts from code. Register implementations in DI; the Starter Kit reads them
/// once at start-up, before the schema installer writes the style pickers, so a registered layout is offered to
/// editors on the next upgrade.
/// </summary>
public interface ICustomComponentVariantProvider
{
    IEnumerable<CustomComponentVariant> GetVariants();
}

/// <summary>
/// 0.104 (#438): what a custom layout must satisfy before it reaches a style picker or a file path. Nothing here
/// trusts editor input: these ids come from code, and are checked once at start-up.
/// </summary>
public static partial class CustomComponentVariantRules
{
    /// <summary>The vendor prefix the package keeps for itself.</summary>
    public const string ReservedVendor = "umbfy";

    /// <summary>The only folder a registered stylesheet may come from.</summary>
    public const string AppPluginsRoot = "/App_Plugins/";

    [GeneratedRegex("^[a-z0-9]+(-[a-z0-9]+)*\\.[a-z0-9]+(-[a-z0-9]+)*$", RegexOptions.CultureInvariant)]
    private static partial Regex NamespacedId();

    /// <summary>Says why a layout cannot be registered, or null when it can.</summary>
    public static string? Reject(CustomComponentVariant variant)
    {
        ArgumentNullException.ThrowIfNull(variant);

        if (string.IsNullOrWhiteSpace(variant.ComponentId))
        {
            return "a custom layout must name the component it belongs to";
        }

        if (string.IsNullOrWhiteSpace(variant.Id) || !NamespacedId().IsMatch(variant.Id))
        {
            return $"'{variant.Id}' is not a namespaced layout id: use lower-case vendor.name, e.g. acme.split-hero";
        }

        if (string.Equals(variant.Vendor, ReservedVendor, StringComparison.Ordinal))
        {
            return $"'{variant.Id}' uses the vendor the package keeps for itself: choose your own";
        }

        if (string.IsNullOrWhiteSpace(variant.Name))
        {
            return $"'{variant.Id}' has no name to show an editor";
        }

        if (variant.Stylesheet is { Length: > 0 } sheet && RejectStylesheet(variant.Id, sheet) is { } sheetRefusal)
        {
            return sheetRefusal;
        }

        return null;
    }

    /// <summary>
    /// Says why a layout's stylesheet path cannot be used, or null when it can. The path goes into a
    /// <c>&lt;link href&gt;</c>, so only an app-rooted path under <c>/App_Plugins/</c> is taken: no scheme, no
    /// network-path reference, no traversal, no backslashes, and it must be a <c>.css</c> file.
    /// </summary>
    public static string? RejectStylesheet(string id, string path)
    {
        ArgumentNullException.ThrowIfNull(path);

        string trimmed = path.Trim();
        if (!trimmed.StartsWith(AppPluginsRoot, StringComparison.Ordinal))
        {
            return $"'{id}' points its stylesheet at '{path}': put it under {AppPluginsRoot} and give the path from the site root";
        }

        if (trimmed.Contains("..", StringComparison.Ordinal)
            || trimmed.Contains('\\', StringComparison.Ordinal)
            || trimmed.Contains("//", StringComparison.Ordinal)
            || trimmed.Contains(':', StringComparison.Ordinal)
            || trimmed.Any(char.IsControl))
        {
            return $"'{id}' has a stylesheet path that is not a plain path under the site: '{path}'";
        }

        string file = trimmed.Split('?', 2)[0].Split('#', 2)[0];
        if (!file.EndsWith(".css", StringComparison.OrdinalIgnoreCase))
        {
            return $"'{id}' points its stylesheet at '{path}', which is not a .css file";
        }

        return null;
    }
}
