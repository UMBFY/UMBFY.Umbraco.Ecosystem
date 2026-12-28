using System.Globalization;
using System.Net;
using System.Text.RegularExpressions;
using UMBFY.Umbraco.ContentStudio.Discovery.Models;
using UMBFY.Umbraco.ContentStudio.Health.Models;

namespace UMBFY.Umbraco.ContentStudio.PageContent;

public static class PageQualityRules
{
    public const string PageFieldsNotMapped = "page-fields-not-mapped";
    public const string PageHeadingMissing = "page-heading-missing";
    public const string SeoTitleMissing = "seo-title-missing";
    public const string SeoTitleLength = "seo-title-length";
    public const string SeoDescriptionMissing = "seo-description-missing";
    public const string SeoDescriptionLength = "seo-description-length";
    public const string IntroMissing = "intro-missing";
    public const string HeadingOrder = "heading-order";
    public const string LongParagraph = "long-paragraph";
    public const string RepeatedText = "repeated-text";
    public const string RepeatedPhrase = "repeated-phrase";
    public const string PlaceholderText = "placeholder-text";
    public const string UnverifiedFact = "unverified-fact";
    public const string NoLink = "no-link";
    public const string NumberChanged = "number-changed";
    public const string NameChanged = "name-changed";
}

public static class PageQualitySeverities
{
    public const string Warning = "warning";
    public const string Info = "info";
}

/// <summary>Something a reviewer should look at. <see cref="SectionId"/> is null when it concerns the whole page.</summary>
public sealed record PageQualityFinding(string Rule, string Severity, string? SectionId, string Detail);

/// <summary>
/// Deterministic checks of written text for readers, search and AI answer tools. No AI: a model cannot be trusted to
/// grade itself. Findings advise the reviewer and never block.
/// </summary>
public static partial class PageQualityChecker
{
    private const int SeoTitleMin = 30;
    internal const int SeoTitleMax = 60;
    private const int SeoDescriptionMin = 70;
    internal const int SeoDescriptionMax = 160;
    private const int IntroMinWords = 8;
    private const int LongParagraphWords = 120;
    private const int RepeatedTextMinWords = 5;
    private const int PhraseWords = 4;
    private const int PhraseLimit = 4;

    public static IReadOnlyList<PageQualityFinding> Check(IReadOnlyList<PageContentSection> sections)
    {
        ArgumentNullException.ThrowIfNull(sections);
        PageContentSection[] written = [.. sections.Where(s => s.State == PageSectionStates.Written)];
        var findings = new List<PageQualityFinding>();
        CheckPageFields(written.FirstOrDefault(s => s.SectionId == PageContentSection.PageFieldsId), findings);
        CheckPage(sections, written, findings);
        foreach (PageContentSection section in written)
            CheckSection(section, findings);
        CheckRepetition(written, findings);
        return findings;
    }

    /// <summary>Numbers and links in the text that are in none of the supplied sources, so a person must confirm them.</summary>
    public static IReadOnlyList<string> UnverifiedFacts(IReadOnlyList<PageContentValue> values, IEnumerable<string> sources)
    {
        ArgumentNullException.ThrowIfNull(values);
        ArgumentNullException.ThrowIfNull(sources);
        string source = string.Join('\n', sources);
        HashSet<string> known = [.. Numbers().Matches(source).Select(m => NormalizeNumber(m.Groups["n"].Value))];
        var unverified = new List<string>();
        foreach (PageContentValue value in Leaves(values))
        {
            foreach (Match match in Numbers().Matches(Plain(value)))
            {
                string number = NormalizeNumber(match.Groups["n"].Value);

                // "Three steps" or "2 people" is ordinary writing; "2 %", "€2" and "4.5" are claims.
                bool claim = match.Groups["before"].Length > 0 || match.Groups["after"].Length > 0;
                bool small = int.TryParse(number, NumberStyles.None, CultureInfo.InvariantCulture, out int n) && n <= 10;
                if ((claim || !small) && !known.Contains(number))
                    unverified.Add(match.Value.Trim());
            }

            if (value.Kind != PropertyEditorKind.RichText)
                continue;
            foreach (Match match in Links().Matches(value.Text))
            {
                string href = WebUtility.HtmlDecode(match.Groups[1].Value).Trim();
                string address = href.StartsWith("mailto:", StringComparison.OrdinalIgnoreCase) ? href[7..] : href;
                if (!address.StartsWith('#') && !source.Contains(address.TrimEnd('/'), StringComparison.OrdinalIgnoreCase))
                    unverified.Add(href);
            }
        }

        return [.. unverified.Distinct(StringComparer.Ordinal).Take(20)];
    }

    /// <summary>What the model is told when a reviewer asks for a rewrite. Null when a rewrite cannot help.</summary>
    internal static string? FixHint(PageQualityFinding finding) => finding.Rule switch
    {
        PageQualityRules.SeoTitleMissing => "The search title is empty.",
        PageQualityRules.SeoTitleLength => $"The search title has {finding.Detail} characters. Use {SeoTitleMin} to {SeoTitleMax}.",
        PageQualityRules.SeoDescriptionMissing => "The search description is empty.",
        PageQualityRules.SeoDescriptionLength =>
            $"The search description has {finding.Detail} characters. Use {SeoDescriptionMin} to {SeoDescriptionMax}.",
        PageQualityRules.HeadingOrder => "Headings skip a level. Use h2, then h3, then h4.",
        PageQualityRules.LongParagraph => "A paragraph is too long. Split it.",
        PageQualityRules.RepeatedText => $"This text is already used elsewhere on the page: {finding.Detail}",
        PageQualityRules.PlaceholderText => $"Placeholder text was left in: {finding.Detail}",
        PageQualityRules.UnverifiedFact => $"This is not in the supplied information. Remove it: {finding.Detail}",
        _ => null,
    };

    private static void CheckPageFields(PageContentSection? page, List<PageQualityFinding> findings)
    {
        if (page is null)
        {
            findings.Add(new(PageQualityRules.PageFieldsNotMapped, PageQualitySeverities.Info, null, string.Empty));
            return;
        }

        if (Text(SemanticRole.PageHeading).Length == 0)
            Add(PageQualityRules.PageHeadingMissing, PageQualitySeverities.Info, string.Empty);
        Length(SemanticRole.SeoTitle, SeoTitleMin, SeoTitleMax, PageQualityRules.SeoTitleMissing, PageQualityRules.SeoTitleLength);
        Length(
            SemanticRole.SeoDescription, SeoDescriptionMin, SeoDescriptionMax,
            PageQualityRules.SeoDescriptionMissing, PageQualityRules.SeoDescriptionLength);

        string Text(string role) => page.Values.FirstOrDefault(v => v.Key == role)?.Text ?? string.Empty;

        void Add(string rule, string severity, string detail) => findings.Add(new(rule, severity, page.SectionId, detail));

        void Length(string role, int min, int max, string missing, string length)
        {
            int count = new StringInfo(Text(role)).LengthInTextElements;
            if (count == 0)
                Add(missing, PageQualitySeverities.Warning, string.Empty);
            // Scripts that write a word in one or two characters need far fewer of them.
            else if (count > max || (count < min && !Text(role).Any(IsUnspacedScript)))
                Add(length, PageQualitySeverities.Warning, count.ToString(CultureInfo.InvariantCulture));
        }
    }

    private static void CheckPage(
        IReadOnlyList<PageContentSection> all,
        PageContentSection[] written,
        List<PageQualityFinding> findings)
    {
        PageContentSection[] blocks = [.. written.Where(s => s.SectionId != PageContentSection.PageFieldsId)];
        if (blocks.Length == 0)
            return;

        IEnumerable<PageContentValue> top = blocks.Take(2).SelectMany(s => s.Values)
            .Concat(written.Except(blocks).SelectMany(s => s.Values)
                .Where(v => v.Key is SemanticRole.MainContent or SemanticRole.SupportingHeading));
        if (!Leaves(top).SelectMany(v => Sentences(Plain(v))).Any(s => WordCount(s) >= IntroMinWords))
            findings.Add(new(PageQualityRules.IntroMissing, PageQualitySeverities.Warning, null, string.Empty));

        if (all.All(s => s.Gaps.All(g => g.Kind != PageContentGapKinds.Link))
            && !Leaves(written.SelectMany(s => s.Values)).Any(v => v.Kind == PropertyEditorKind.RichText && Links().IsMatch(v.Text)))
        {
            findings.Add(new(PageQualityRules.NoLink, PageQualitySeverities.Info, null, string.Empty));
        }
    }

    private static void CheckSection(PageContentSection section, List<PageQualityFinding> findings)
    {
        foreach (string fact in section.UnverifiedFacts)
            findings.Add(new(PageQualityRules.UnverifiedFact, PageQualitySeverities.Warning, section.SectionId, fact));

        foreach (PageContentValue value in Leaves(section.Values))
        {
            string plain = Plain(value);
            if (Placeholders().Match(plain) is { Success: true } placeholder)
                findings.Add(new(PageQualityRules.PlaceholderText, PageQualitySeverities.Warning, section.SectionId, Shorten(placeholder.Value)));
            if (plain.Split('\n').FirstOrDefault(p => WordCount(p) > LongParagraphWords) is { } paragraph)
                findings.Add(new(PageQualityRules.LongParagraph, PageQualitySeverities.Info, section.SectionId, Shorten(paragraph)));

            if (value.Kind != PropertyEditorKind.RichText)
                continue;
            int previous = 0;
            foreach (int level in Headings().Matches(value.Text).Select(m => m.Groups[1].Value[0] - '0'))
            {
                // The first heading may be h2 or h3, because the block can supply the one above it.
                if (level > (previous == 0 ? 3 : previous + 1))
                {
                    findings.Add(new(PageQualityRules.HeadingOrder, PageQualitySeverities.Warning, section.SectionId, value.Name));
                    break;
                }

                previous = level;
            }
        }
    }

    private static void CheckRepetition(PageContentSection[] written, List<PageQualityFinding> findings)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var phrases = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (PageContentSection section in written)
        {
            // Search and social texts repeat the page on purpose.
            IEnumerable<PageContentValue> values = section.SectionId == PageContentSection.PageFieldsId
                ? section.Values.Where(v => v.Key is SemanticRole.PageHeading or SemanticRole.SupportingHeading or SemanticRole.MainContent)
                : section.Values;
            foreach (string sentence in Leaves(values).SelectMany(v => Sentences(Plain(v))))
            {
                string[] words = [.. Words().Matches(sentence).Select(m => m.Value.ToLowerInvariant())];
                if (WordCount(sentence) >= RepeatedTextMinWords && !seen.Add(string.Join(' ', words)))
                    findings.Add(new(PageQualityRules.RepeatedText, PageQualitySeverities.Warning, section.SectionId, Shorten(sentence)));
                for (int i = 0; i + PhraseWords <= words.Length; i++)
                {
                    string phrase = string.Join(' ', words, i, PhraseWords);
                    phrases[phrase] = phrases.GetValueOrDefault(phrase) + 1;
                }
            }
        }

        KeyValuePair<string, int> most = phrases.OrderByDescending(p => p.Value).FirstOrDefault();
        if (most.Value >= PhraseLimit)
            findings.Add(new(PageQualityRules.RepeatedPhrase, PageQualitySeverities.Warning, null, most.Key));
    }

    internal static IEnumerable<PageContentValue> Leaves(IEnumerable<PageContentValue> values) =>
        values.SelectMany(v => v.Items.Count > 0 ? Leaves(v.Items.SelectMany(i => i.Values)) : [v]);

    /// <summary>One line per paragraph, heading or list item.</summary>
    private static string Plain(PageContentValue value) =>
        value.Kind == PropertyEditorKind.RichText
            ? WebUtility.HtmlDecode(Tags().Replace(BlockEnds().Replace(value.Text, "\n"), string.Empty)).Trim()
            : value.Text;

    private static IEnumerable<string> Sentences(string text) =>
        SentenceEnds().Split(text).Select(s => s.Trim()).Where(s => s.Length > 0);

    /// <summary>Chinese, Japanese and Thai do not separate words, so two of their characters count as one word.</summary>
    private static int WordCount(string text)
    {
        int unspaced = text.Count(IsUnspacedScript);
        return unspaced == 0 ? Words().Count(text) : (unspaced / 2) + Words().Matches(text).Count(m => !m.Value.Any(IsUnspacedScript));
    }

    private static bool IsUnspacedScript(char c) => c is (>= '\u3040' and <= '\u30FF') or (>= '\u3400' and <= '\u9FFF') or (>= '\u0E00' and <= '\u0EFF');

    /// <summary>1,200 and 1.200 are the same number; 4,5 and 4.5 are the same number.</summary>
    private static string NormalizeNumber(string number)
    {
        string digits = string.Concat(number.Select(c => char.IsDigit(c)
            ? (char)('0' + CharUnicodeInfo.GetDecimalDigitValue(c))
            : c));
        return ThousandSeparators().Replace(digits, string.Empty).Replace(',', '.');
    }

    private static string Shorten(string text) => text.Length <= 120 ? text : text[..117] + "...";

    [GeneratedRegex(@"(?<before>[$€£¥₹]\s?)?(?<![\p{L}\d])(?<n>\d+(?:[.,'’\u00A0\u202F]\d+)*)(?<after>\s?[%$€£¥₹])?")]
    private static partial Regex Numbers();

    [GeneratedRegex(@"[.,'’\u00A0\u202F](?=[0-9]{3}(?![0-9]))")]
    private static partial Regex ThousandSeparators();

    [GeneratedRegex("<a [^>]*href=\"([^\"]+)\"", RegexOptions.IgnoreCase)]
    private static partial Regex Links();

    [GeneratedRegex("<h([1-6])[ >]", RegexOptions.IgnoreCase)]
    private static partial Regex Headings();

    [GeneratedRegex("</(?:p|h[1-6]|li)>|<br ?/?>", RegexOptions.IgnoreCase)]
    private static partial Regex BlockEnds();

    [GeneratedRegex("<[^>]+>")]
    private static partial Regex Tags();

    [GeneratedRegex(@"(?<=[.!?…])\s+|(?<=[。！？])|\n")]
    private static partial Regex SentenceEnds();

    [GeneratedRegex(@"[\p{L}\p{M}\p{N}]+")]
    private static partial Regex Words();

    [GeneratedRegex(@"lorem ipsum|\{\{[^}]*\}\}|\[(?:insert|your|add|company|name|todo)\b[^\]]*\]|\bTODO\b|\bTBD\b|\bXXX+\b", RegexOptions.IgnoreCase)]
    private static partial Regex Placeholders();
}
