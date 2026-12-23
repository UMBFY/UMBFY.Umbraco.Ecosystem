using System.Text;
using UMBFY.Umbraco.ContentStudio.Health.Models;

namespace UMBFY.Umbraco.ContentStudio.Generation;

/// <summary>
/// Editorial rules for content that has to convert readers, rank in search and be quotable by AI answer tools. Trusted
/// prompt text; limits are guidance only, and the schema's own maximum length always wins.
/// </summary>
internal static class ContentPlaybook
{
    private const string Principles =
        """

        Editorial rules:
        - Write for one reader with one goal. Lead with the benefit to them, then the supporting detail.
        - Be specific. Use only facts, numbers and names present in the supplied segments; leave out what is not supplied.
        - Answer the page's main question in the first one or two sentences, so the answer still makes sense when quoted alone.
        - Name the subject explicitly instead of "we", "it" or "this" where a sentence could be quoted out of context.
        - Use the reader's own search wording naturally. Never repeat a phrase for ranking.
        - Prefer short sentences, active voice and concrete verbs. No filler, hype or generic openings.
        - Every field must agree with the others on topic, promise and terminology.
        """;

    public static string Build(IEnumerable<string> roles, string? culture)
    {
        ArgumentNullException.ThrowIfNull(roles);
        var text = new StringBuilder(Principles.ReplaceLineEndings("\n")).Append('\n');
        text.Append(string.IsNullOrWhiteSpace(culture)
            ? "- Write in the language of the existing content.\n"
            : $"- Write in the language and regional conventions of culture '{culture.Trim()}'.\n");

        foreach (string role in roles.Distinct(StringComparer.Ordinal))
        {
            if (Guidance(role) is string guidance)
                text.Append("- ").Append(role).Append(": ").Append(guidance).Append('\n');
        }

        return text.ToString();
    }

    private static string? Guidance(string role) => role switch
    {
        SemanticRole.PageHeading =>
            "one clear statement of what the page offers and for whom. Do not copy the SEO title word for word.",
        SemanticRole.SupportingHeading =>
            "extend the page heading with the main benefit or proof. Do not repeat it.",
        SemanticRole.MainContent =>
            "open with the direct answer or offer. Then use descriptive headings, phrased as real reader questions where that "
            + "fits, short paragraphs, and lists for steps or comparisons. End with one clear next step.",
        SemanticRole.SeoTitle =>
            "aim for 50 to 60 characters. Put the main topic first and make it unique to this page.",
        SemanticRole.SeoDescription =>
            "aim for 120 to 155 characters. Summarise the answer or offer and give a reason to click.",
        SemanticRole.SocialTitle =>
            "aim for up to 60 characters. Make it interesting without withholding what the page is about.",
        SemanticRole.SocialDescription =>
            "aim for up to 125 characters. Give one concrete reason to open the page.",
        _ => null,
    };
}
