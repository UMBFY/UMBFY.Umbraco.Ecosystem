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
public sealed record CustomComponentVariant(
    string ComponentId,
    string Id,
    string Name,
    string Description = "",
    IReadOnlyList<string>? AssetDependencies = null)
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

        return null;
    }
}
