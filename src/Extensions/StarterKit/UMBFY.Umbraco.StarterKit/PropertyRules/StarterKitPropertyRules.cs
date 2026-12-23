using UMBFY.Umbraco.StarterKit.Components.Schema;

namespace UMBFY.Umbraco.StarterKit.PropertyRules;

/// <summary>
/// One element type's properties, as this package needs to see them to write a rule for it. A record rather
/// than Umbraco's <c>IContentType</c> so the rule building is testable without a content type service.
/// </summary>
/// <param name="Key">The element type's key.</param>
/// <param name="Alias">The element type's alias, the fallback an import matches on.</param>
/// <param name="Properties">Property alias to property type key, for the properties the element actually has.</param>
public sealed record RuleElement(Guid Key, string Alias, IReadOnlyDictionary<string, Guid> Properties);

/// <summary>
/// The intro and outro rules (and, since 0.105, the Theme's own-font rules) this package would like UMBFY Property Rules to hold, as that package's own
/// import payload.
///
/// Umbraco itself has no conditional property visibility: "Show intro" and "Show outro" govern the rendered
/// page, and the fields they govern stay on screen either way. UMBFY Property Rules (free, MIT, standalone)
/// adds exactly that, and this builds the rules for it so nobody has to write 50 of them by hand.
///
/// It writes the payload and nothing else. This package does not reference Property Rules (ADR-0002: packages
/// never reference each other), does not install it, does not write its tables and does nothing if it is not
/// there. An administrator imports the file under Settings, which is also what makes the change theirs.
/// </summary>
public static class StarterKitPropertyRules
{
    /// <summary>The format version of Property Rules' export document that this writes.</summary>
    public const int FormatVersion = 1;

    /// <summary>The rule specification schema version that this writes.</summary>
    public const int RuleSchemaVersion = 1;

    /// <summary>
    /// Namespace for the rule ids. The id is derived from the element type and the part ("intro" or "outro"),
    /// so importing the file twice updates the same two rules instead of adding another pair, and an
    /// administrator who has since edited one keeps their edit unless they ask for an overwrite.
    /// </summary>
    private static readonly Guid RuleNamespace = Guid.Parse("a1000001-0435-4000-8000-000000000001");

    /// <summary>
    /// The intro's switch and the fields it governs, in the order the renderer writes them. 0.105: Text Section and
    /// FAQ name their intro text "introduction".
    /// </summary>
    private static readonly string[] IntroTargets = ["heading", "description", "introduction"];

    /// <summary>The outro's switch and the three fields that make up the closing block.</summary>
    private static readonly string[] OutroTargets =
    [
        ComponentSchemaAliases.OutroHeadingAlias,
        ComponentSchemaAliases.OutroDescriptionAlias,
        ComponentSchemaAliases.OutroButtonsAlias,
    ];

    /// <summary>The value the font picker stores for a font of the site's own.</summary>
    internal const string CustomFont = "custom";

    private static string[] FontTargets(string role) =>
        [$"font{role}Name", $"font{role}Category", $"font{role}Files"];

    /// <summary>
    /// Builds the import payload for the element types given. An element with neither switch is passed over,
    /// and a rule only ever targets fields the element actually has, so an import resolves every reference.
    /// </summary>
    public static RulesExport Build(IEnumerable<RuleElement> elements, DateTimeOffset writtenUtc)
    {
        List<ExportedRule> rules = [];

        foreach (RuleElement element in elements.OrderBy(e => e.Alias, StringComparer.Ordinal))
        {
            // "Show intro" is on unless turned off, and a block that was never opened stores nothing for it. Property
            // Rules reads an empty value as not ticked, so "is ticked" would hide the heading of every existing block.
            // The rule therefore fires on an explicit off only: "equals false" never matches an empty value.
            Add(rules, element, ComponentSchemaAliases.ShowIntroAlias, IntroTargets, "intro",
                "Intro: the section header follows its switch",
                "While \"Show intro\" is on, the heading and the text under it are shown. Off hides them here as "
                + "well as on the page; nothing is cleared.",
                "equals", ["false"], hideOnMatch: true);

            Add(rules, element, ComponentSchemaAliases.ShowOutroAlias, OutroTargets, "outro",
                "Outro: the closing block follows its switch",
                "While \"Show outro\" is on, the closing heading, text and buttons are shown. Off hides them here "
                + "as well as on the page; nothing is cleared.");

            // 0.105: on the Theme, a font's name, fallback category and Media files describe a font of the site's
            // own, so they show only while "Your own font" is the choice.
            Add(rules, element, "fontHeadingId", FontTargets("Heading"), "heading-font",
                "Heading font: your own font's fields follow the choice",
                "The heading font's name, category and files show while \"Your own font\" is picked. Another "
                + "choice hides them; nothing is cleared.",
                "equals", [CustomFont]);
            Add(rules, element, "fontBodyId", FontTargets("Body"), "body-font",
                "Body font: your own font's fields follow the choice",
                "The body font's name, category and files show while \"Your own font\" is picked. Another "
                + "choice hides them; nothing is cleared.",
                "equals", [CustomFont]);
        }

        return new RulesExport(FormatVersion, writtenUtc, rules);
    }

    private static void Add(
        List<ExportedRule> rules,
        RuleElement element,
        string switchAlias,
        IReadOnlyList<string> targetAliases,
        string part,
        string name,
        string description,
        string @operator = "isTrue",
        IReadOnlyList<string>? values = null,
        bool hideOnMatch = false)
    {
        if (!element.Properties.TryGetValue(switchAlias, out Guid switchKey))
        {
            return;
        }

        List<RuleTarget> targets = [];
        foreach (string alias in targetAliases)
        {
            if (element.Properties.TryGetValue(alias, out Guid key))
            {
                // Show on match, hide otherwise. A target that acted only on the match would leave the field
                // hidden for good the first time the switch went off.
                targets.Add(hideOnMatch
                    ? new RuleTarget(key, alias, "currentElement", Hide, Show)
                    : new RuleTarget(key, alias, "currentElement", Show, Hide));
            }
        }

        if (targets.Count == 0)
        {
            return;
        }

        rules.Add(new ExportedRule(
            RuleId(element.Key, part),
            element.Key,
            element.Alias,
            name,
            description,
            Enabled: true,
            Priority: 0,
            new RuleSpecification(
                RuleSchemaVersion,
                new RuleConditionGroup("and", [new RuleCondition(switchKey, switchAlias, "currentElement", @operator, values ?? [])], []),
                targets)));
    }

    private static RuleActions Show => new("show", "noChange", "noChange");

    private static RuleActions Hide => new("hide", "noChange", "noChange");

    /// <summary>
    /// A stable id for one element type's rule: the namespace, the element key and the part, hashed. Any
    /// deterministic derivation would do; what matters is that the same site always produces the same id.
    /// </summary>
    internal static Guid RuleId(Guid elementKey, string part)
    {
        byte[] seed = [.. RuleNamespace.ToByteArray(), .. elementKey.ToByteArray(), .. System.Text.Encoding.UTF8.GetBytes(part)];
        byte[] hash = System.Security.Cryptography.SHA256.HashData(seed);
        return new Guid(hash.AsSpan(0, 16));
    }
}
