using System.Text.RegularExpressions;
using UMBFY.Umbraco.ContentStudio.Discovery.Models;

namespace UMBFY.Umbraco.ContentStudio.ComponentIntelligence;

/// <summary>
/// Deterministic, kit-agnostic purpose suggestions from property shapes and soft name/alias tokens.
/// Never requires Starter Kit aliases. UI must show <see cref="PurposeMatchStrength"/>, not %.
/// </summary>
public static partial class ComponentPurposeSuggestor
{
    private static readonly (string PurposeId, string DisplayName, string[] Tokens)[] TokenCatalog =
    [
        (ComponentPurposeIds.Hero, "Hero", ["hero", "banner", "jumbotron", "masthead"]),
        (ComponentPurposeIds.Introduction, "Introduction", ["intro", "introduction", "lede", "preamble"]),
        (ComponentPurposeIds.RichContent, "Rich Content", ["rich", "body", "article", "content", "prose", "wysiwyg"]),
        (ComponentPurposeIds.ServiceGrid, "Service Grid", ["service", "services", "feature", "features", "card", "cards", "grid"]),
        (ComponentPurposeIds.Faq, "FAQ", ["faq", "faqs", "question", "questions", "accordion"]),
        (ComponentPurposeIds.Cta, "Call to Action", ["cta", "calltoaction", "call-to-action", "action"]),
        (ComponentPurposeIds.Testimonials, "Testimonials", ["testimonial", "testimonials", "review", "reviews", "quote"]),
        (ComponentPurposeIds.LayoutContainer, "Layout Container", ["layout", "container", "section", "wrapper", "row", "column"]),
    ];

    public static ComponentPurposeSuggestion Suggest(
        ContentTypeProfile type,
        bool hasNestedBlockEditor = false)
    {
        ArgumentNullException.ThrowIfNull(type);

        HashSet<string> tokens = Tokenize(type.Alias, type.Name);
        foreach (PropertyCapability property in type.Properties)
        {
            foreach (string token in Tokenize(property.Alias, property.Name))
                tokens.Add(token);
        }

        var scores = new Dictionary<string, double>(StringComparer.Ordinal);
        var evidence = new List<string>();
        void Add(string id, double score, string reason)
        {
            scores[id] = scores.TryGetValue(id, out double existing) ? existing + score : score;
            evidence.Add(reason);
        }

        foreach ((string purposeId, _, string[] purposeTokens) in TokenCatalog)
        {
            foreach (string purposeToken in purposeTokens)
            {
                if (tokens.Contains(purposeToken))
                    Add(purposeId, 0.35, $"Token '{purposeToken}' matched purpose {purposeId}.");
            }
        }

        int textCount = type.Properties.Count(p =>
            p.Kind is PropertyEditorKind.ShortText or PropertyEditorKind.LongText or PropertyEditorKind.RichText);
        int mediaCount = type.Properties.Count(p => p.Kind is PropertyEditorKind.MediaPicker);
        int linkCount = type.Properties.Count(p =>
            p.Kind is PropertyEditorKind.MultiUrlPicker or PropertyEditorKind.ContentPicker);
        bool hasRich = type.Properties.Any(p => p.Kind is PropertyEditorKind.RichText or PropertyEditorKind.LongText);
        bool hasHeading = type.Properties.Any(p =>
            p.Kind is PropertyEditorKind.ShortText
            && Tokenize(p.Alias, p.Name).Overlaps(["title", "heading", "headline", "name"]));
        bool hasQuestion = tokens.Overlaps(["question", "questions", "faq", "answer", "answers"]);
        bool hasQuote = tokens.Overlaps(["quote", "testimonial", "author", "review"]);

        if (hasHeading && mediaCount > 0 && (linkCount > 0 || tokens.Contains("cta") || tokens.Contains("hero")))
            Add(ComponentPurposeIds.Hero, 0.45, "Heading + media + CTA/link shape.");
        if (hasHeading && hasRich && mediaCount == 0 && linkCount == 0)
            Add(ComponentPurposeIds.Introduction, 0.3, "Heading + rich text without media/links.");
        if (hasRich && textCount >= 1)
            Add(ComponentPurposeIds.RichContent, 0.25, "Rich/long text properties present.");
        if (hasNestedBlockEditor || type.Properties.Any(p => p.Kind is PropertyEditorKind.BlockGrid or PropertyEditorKind.BlockList))
            Add(ComponentPurposeIds.LayoutContainer, 0.4, "Nested Block Grid/List property present.");
        if (hasQuestion)
            Add(ComponentPurposeIds.Faq, 0.5, "FAQ/question tokens present.");
        if (hasQuote)
            Add(ComponentPurposeIds.Testimonials, 0.45, "Testimonial/quote tokens present.");
        if (linkCount > 0 && textCount <= 2 && !hasRich)
            Add(ComponentPurposeIds.Cta, 0.35, "Short text + link shape without rich body.");
        if (tokens.Overlaps(["service", "services", "feature", "features", "card", "cards"]))
            Add(ComponentPurposeIds.ServiceGrid, 0.35, "Service/feature/card tokens present.");

        if (scores.Count == 0)
        {
            string fallback = hasNestedBlockEditor || type.Properties.Any(p =>
                p.Kind is PropertyEditorKind.BlockGrid or PropertyEditorKind.BlockList)
                ? ComponentPurposeIds.LayoutContainer
                : ComponentPurposeIds.Generic;
            return Create(
                fallback,
                0.2,
                "No strong structural signals; classified as a generic or layout component.",
                PurposeMatchStrength.Unclassified,
                [],
                ["No deterministic purpose tokens or structural heuristics matched."]);
        }

        List<KeyValuePair<string, double>> ranked = scores
            .OrderByDescending(kv => kv.Value)
            .ThenBy(kv => kv.Key, StringComparer.Ordinal)
            .ToList();

        string top = ranked[0].Key;
        double confidence = Math.Clamp(ranked[0].Value, 0.15, 0.95);
        string[] alternates = ranked.Skip(1).Take(3).Select(kv => kv.Key).ToArray();
        int nearTop = ranked.Skip(1).Count(kv => Math.Abs(kv.Value - ranked[0].Value) <= 0.15);
        string matchStrength = PurposeMatchStrength.FromConfidence(confidence, nearTop);
        string explanation = BuildExplanation(top, tokens, hasNestedBlockEditor);
        return Create(top, confidence, explanation, matchStrength, alternates, evidence.Distinct().Take(8).ToArray());
    }

    public static ComponentPurposeSuggestion SuggestForBlockLabel(
        string? label,
        string? contentAlias,
        bool hasAreas)
    {
        var synthetic = new ContentTypeProfile
        {
            Key = Guid.Empty,
            Alias = contentAlias ?? "block",
            Name = label ?? contentAlias ?? "Block",
            IsElement = true,
            Properties = [],
        };
        return Suggest(synthetic, hasNestedBlockEditor: hasAreas);
    }

    /// <summary>A purpose that somebody chose, instead of one read from names and fields.</summary>
    internal static ComponentPurposeSuggestion Chosen(string purposeId, bool byAi) =>
        Create(purposeId, 1, byAi ? "Chosen by AI from the names of the block and its fields." : "Chosen by a person.", PurposeMatchStrength.StrongMatch);

    private static ComponentPurposeSuggestion Create(
        string purposeId,
        double confidence,
        string explanation,
        string matchStrength,
        IReadOnlyList<string>? alternates = null,
        IReadOnlyList<string>? evidence = null) =>
        new()
        {
            PurposeId = purposeId,
            DisplayName = DisplayName(purposeId),
            Explanation = explanation,
            Confidence = Math.Round(confidence, 2, MidpointRounding.AwayFromZero),
            MatchStrength = matchStrength,
            AlternatePurposeIds = alternates ?? [],
            Evidence = evidence ?? [],
        };

    internal static string DisplayName(string purposeId) =>
        TokenCatalog.FirstOrDefault(t => t.PurposeId == purposeId).DisplayName
        ?? (purposeId == ComponentPurposeIds.Generic ? "Generic" : purposeId);

    private static string BuildExplanation(string purposeId, HashSet<string> tokens, bool nested)
    {
        string tokenHint = tokens.Count == 0
            ? "property shape"
            : "tokens [" + string.Join(", ", tokens.OrderBy(t => t).Take(6)) + "]";
        return purposeId switch
        {
            ComponentPurposeIds.Hero => $"Hero-like signals from {tokenHint} (heading/media/CTA shape).",
            ComponentPurposeIds.Faq => $"FAQ-like signals from {tokenHint}.",
            ComponentPurposeIds.Testimonials => $"Testimonial-like signals from {tokenHint}.",
            ComponentPurposeIds.LayoutContainer => nested
                ? "Contains nested Block Grid/List structure suitable as a layout container."
                : $"Layout/container signals from {tokenHint}.",
            ComponentPurposeIds.Cta => $"Call-to-action signals from {tokenHint}.",
            ComponentPurposeIds.ServiceGrid => $"Service/feature grid signals from {tokenHint}.",
            ComponentPurposeIds.Introduction => $"Introduction signals from {tokenHint}.",
            ComponentPurposeIds.RichContent => $"Rich content signals from {tokenHint}.",
            _ => $"Generic classification from {tokenHint}.",
        };
    }

    private static HashSet<string> Tokenize(params string?[] parts)
    {
        var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (string? part in parts)
        {
            if (string.IsNullOrWhiteSpace(part))
                continue;

            string trimmed = part.Trim();
            string spaced = CamelBoundary().Replace(trimmed, " $1");
            foreach (string piece in SeparatorSplit().Split(spaced.ToLowerInvariant()))
            {
                if (piece.Length < 2)
                    continue;
                set.Add(piece);
            }

            string compact = NonAlphanumeric().Replace(trimmed.ToLowerInvariant(), string.Empty);
            if (compact.Length >= 3)
                set.Add(compact);
        }

        return set;
    }

    [GeneratedRegex(@"[^a-z0-9]+", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase)]
    private static partial Regex NonAlphanumeric();

    [GeneratedRegex(@"([A-Z]+(?![a-z])|[A-Z][a-z]+|[0-9]+)", RegexOptions.CultureInvariant)]
    private static partial Regex CamelBoundary();

    [GeneratedRegex(@"[\s_\-./]+", RegexOptions.CultureInvariant)]
    private static partial Regex SeparatorSplit();
}
