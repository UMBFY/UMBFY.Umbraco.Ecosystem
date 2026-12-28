using System.Text.RegularExpressions;

namespace UMBFY.Umbraco.ContentStudio.PageContent;

/// <summary>Compares the words that describe a place with the words that describe a picture. No AI, any language.</summary>
public static partial class PictureMatch
{
    private const int MaxWords = 20;
    private const int MinWordLength = 3;

    /// <summary>Words this long still match when only the ending differs, such as "bicycle" and "bicycles".</summary>
    private const int MinStemLength = 5;
    private const int MaxEnding = 3;

    /// <summary>Words that say "this is a picture" and nothing about what it shows.</summary>
    private static readonly HashSet<string> Empty = new(StringComparer.OrdinalIgnoreCase)
    {
        "photo", "photos", "photograph", "picture", "image", "images", "img", "illustration", "graphic", "jpg", "jpeg",
        "png", "webp", "gif", "svg", "avif", "copy", "final", "the", "and", "for", "with", "that", "this", "your", "our",
        "from", "are", "shows", "showing", "visible",
    };

    /// <summary>The telling words, in order of appearance.</summary>
    public static IReadOnlyList<string> Words(params IEnumerable<string> texts) => [.. AllWords(texts).Take(MaxWords)];

    /// <summary>Like <see cref="Words"/>, for comparing in memory, where the number of words does not matter.</summary>
    internal static IReadOnlyList<string> AllWords(params IEnumerable<string> texts) =>
    [
        .. texts.SelectMany(t => WordPattern().Matches(t)).Select(m => m.Value.ToLowerInvariant())
            .Where(w => w.Length >= MinWordLength && !Empty.Contains(w))
            .Distinct(StringComparer.Ordinal),
    ];

    /// <summary>How many of the wanted words the picture's own words contain.</summary>
    public static int Score(IReadOnlyList<string> wanted, IReadOnlyList<string> picture)
    {
        ArgumentNullException.ThrowIfNull(wanted);
        ArgumentNullException.ThrowIfNull(picture);
        return wanted.Count(w => picture.Any(p => Same(w, p)));
    }

    /// <summary>The start of every word that <see cref="Score"/> counts as the same as this one.</summary>
    public static string Stem(string word)
    {
        ArgumentNullException.ThrowIfNull(word);
        return word.Length <= MinStemLength ? word : word[..Math.Max(MinStemLength, word.Length - MaxEnding)];
    }

    private static bool Same(string a, string b)
    {
        if (a == b)
            return true;
        (string shorter, string longer) = a.Length <= b.Length ? (a, b) : (b, a);
        return shorter.Length >= MinStemLength && longer.Length - shorter.Length <= MaxEnding
            && longer.StartsWith(shorter, StringComparison.Ordinal);
    }

    /// <summary>Also splits "TeamPhoto2024": file names seldom have spaces.</summary>
    [GeneratedRegex(@"\p{Lu}+(?!\p{Ll})|\p{Lu}?[\p{Ll}\p{Lo}\p{M}]+")]
    private static partial Regex WordPattern();
}
