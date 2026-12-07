using System.Text.Json.Nodes;
using UMBFY.Umbraco.StarterKit.SiteBuilder;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Settings;

namespace UMBFY.Umbraco.StarterKit.StarterSites;

/// <summary>
/// SK-08.10: a kit may describe its header and footer on the Home values (as kits always have). They become the
/// website's own "Website header" and "Website footer" nodes in its Navigation, picked on its settings, so every
/// imported website has a header and footer of its own to edit. A kit that already picks a Website Header or
/// Footer keeps it. Menu Design on the Home values moves onto the menu the header uses.
/// </summary>
public static class KitHeaderFooter
{
    public const string HeaderRef = "website-header";
    public const string FooterRef = "website-footer";
    public const string MenuRef = "website-menu";

    public static StarterSiteBlueprint Normalize(StarterSiteBlueprint kit)
    {
        ArgumentNullException.ThrowIfNull(kit);
        JsonObject home = (JsonObject)kit.Home.Values.DeepClone();
        List<BlueprintSettingsNode> nodes = kit.SettingsNodes.Select(n => n with { Values = (JsonObject)n.Values.DeepClone() }).ToList();

        JsonObject? header = Split(home, HeaderFooterConsolidation.Header, nodes, BlueprintSettingsNode.HeaderType, HeaderRef);
        Split(home, HeaderFooterConsolidation.Footer, nodes, BlueprintSettingsNode.FooterType, FooterRef);

        if (home.Remove(SiteBuilderAliases.MenuDesign, out JsonNode? design) && design is not null && header is not null)
        {
            string? menuRef = (header[SiteBuilderAliases.Menu] as JsonValue)?.GetValue<string>() is { } token &&
                              token.StartsWith(BlueprintTokens.Settings, StringComparison.Ordinal)
                ? token[BlueprintTokens.Settings.Length..]
                : null;
            if (menuRef is not null && nodes.FirstOrDefault(n => n.Ref == menuRef && n.Type == BlueprintSettingsNode.MenuType) is { } menu)
            {
                menu.Values[SiteBuilderAliases.MenuDesign] ??= design;
            }
            else if (menuRef is null)
            {
                // An automatic menu with a design: a Menu without entries (it lists the pages) carries it.
                nodes.Add(new BlueprintSettingsNode(MenuRef, "Main menu", BlueprintSettingsNode.MenuType,
                    new JsonObject { [SiteBuilderAliases.MenuDesign] = design }));
                header[SiteBuilderAliases.Menu] = BlueprintTokens.Settings + MenuRef;
            }
        }

        home.Remove(SiteBuilderAliases.MainNavigation);
        return kit with { Home = kit.Home with { Values = home }, Settings = nodes };
    }

    private static JsonObject? Split(JsonObject home, HeaderFooterConsolidation.Kind kind, List<BlueprintSettingsNode> nodes, string type, string reference)
    {
        JsonObject values = [];
        foreach (string field in kind.Fields.Concat(kind.Switches.Keys))
        {
            if (home.Remove(field, out JsonNode? value) && value is not null)
            {
                values[field] = value;
            }
        }

        if (home.ContainsKey(kind.Picker) || nodes.Any(n => n.Ref == reference))
        {
            return null; // the kit picks its own header/footer
        }

        nodes.Add(new BlueprintSettingsNode(reference, kind.NodeName, type, values));
        home[kind.Picker] = BlueprintTokens.Settings + reference;
        return values;
    }
}
