using System.Globalization;
using System.Text;

namespace UMBFY.Umbraco.StarterKit.ThemeEngine.Designer;

/// <summary>
/// What the Theme Designer can tell about a font file picked in the Media library: whether the browser can
/// use it, and sensible defaults for the family name, weight and style taken from the file name
/// (e.g. <c>brand-sans-bold-italic.woff2</c> → "Brand Sans", 700, italic).
/// </summary>
/// <param name="Url">Site-relative URL of the file.</param>
/// <param name="Format">CSS <c>format()</c> value: <c>woff2</c> or <c>woff</c>.</param>
/// <param name="SuggestedName">A family name guessed from the file name; the editor can change it.</param>
/// <param name="Weight">Weight guessed from the file name (400 when it says nothing).</param>
/// <param name="Style"><c>normal</c> or <c>italic</c>.</param>
public sealed record FontFileDescription(string Url, string Format, string SuggestedName, int Weight, string Style);

/// <summary>Reads what a font file's name says about it. No file system or network access.</summary>
public static class FontFileNaming
{
    /// <summary>Formats a browser loads from a <c>@font-face</c> rule on every current engine.</summary>
    public static readonly IReadOnlyList<string> SupportedExtensions = [".woff2", ".woff"];

    private static readonly (string Token, int Weight)[] Weights =
    [
        ("extrablack", 900), ("ultrablack", 900), ("black", 900), ("heavy", 900),
        ("extrabold", 800), ("ultrabold", 800),
        ("semibold", 600), ("demibold", 600),
        ("bold", 700),
        ("medium", 500),
        ("extralight", 200), ("ultralight", 200),
        ("light", 300),
        ("thin", 100), ("hairline", 100),
        ("book", 400), ("regular", 400), ("normal", 400),
    ];

    private static readonly string[] Noise =
    [
        "webfont", "web", "font", "subset", "latin", "latinext", "variable", "vf", "trial", "v1", "v2",
        "semi", "demi", "ultra", "extra", "italic", "oblique", "roman",
    ];

    /// <summary>
    /// Describes a media file for the designer, or returns an error the editor can act on. Only .woff2 and
    /// .woff are accepted: a .ttf or .otf would work in some browsers but is several times the download.
    /// </summary>
    public static FontFileDescription? Describe(string? url, out string? error)
    {
        string trimmed = url?.Trim() ?? string.Empty;
        if (trimmed.Length == 0)
        {
            error = "That media item has no file.";
            return null;
        }

        string path = trimmed.Split('?', 2)[0].Split('#', 2)[0];
        string extension = Path.GetExtension(path).ToLowerInvariant();
        if (!SupportedExtensions.Contains(extension))
        {
            error = extension.Length == 0
                ? $"'{Path.GetFileName(path)}' has no file extension: upload the font as .woff2 (or .woff)."
                : $"A {extension} font cannot be used here: convert it to .woff2 (or .woff) and upload that.";
            return null;
        }

        string file = Path.GetFileNameWithoutExtension(path);
        bool italic = false;
        int weight = 0;
        foreach (string word in Words(file))
        {
            // Only a word that describes the cut sets the weight, so a family called "Blackmore" is not bold.
            if (!DescribesTheCut(word))
            {
                continue;
            }

            italic |= word.Contains("italic", StringComparison.Ordinal) || word.Contains("oblique", StringComparison.Ordinal);
            if (weight == 0 && Weights.FirstOrDefault(w => word.Contains(w.Token, StringComparison.Ordinal)) is { Weight: > 0 } hit)
            {
                weight = hit.Weight;
            }
        }

        if (weight == 0)
        {
            weight = Numeric(file.ToLowerInvariant()) ?? 400;
        }

        error = null;
        return new FontFileDescription(trimmed, extension == ".woff2" ? "woff2" : "woff", FamilyName(file), weight, italic ? "italic" : "normal");
    }

    /// <summary>A plain family name from a file name: separators become spaces, weight words and noise go.</summary>
    public static string FamilyName(string fileName)
    {
        List<string> words = [];
        foreach (string word in Words(fileName))
        {
            if (DescribesTheCut(word) || (word.All(char.IsDigit) && word.Length <= 4))
            {
                continue;
            }

            words.Add(Capitalise(word));
        }

        string name = string.Join(' ', words).Trim();
        return name.Length == 0 ? "Custom font" : name.Length > 60 ? name[..60].TrimEnd() : name;
    }

    /// <summary>The file name's words, lower-cased: separators and camel-case boundaries both split.</summary>
    private static IEnumerable<string> Words(string fileName)
    {
        string[] parts = fileName
            .Replace('_', ' ').Replace('-', ' ').Replace('.', ' ')
            .Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        foreach (string part in parts)
        {
            string token = new(part.Where(char.IsLetterOrDigit).ToArray());
            if (token.Length == 0)
            {
                continue;
            }

            // A token that says only how the file was cut stays whole, so "SemiBoldItalic" and the
            // lower-cased "semibolditalic" Umbraco stores both read as semibold, not bold. Anything else
            // splits on camel case, so "BrandSans" becomes two words of the family name.
            string whole = token.ToLowerInvariant();
            if (DescribesTheCut(whole))
            {
                yield return whole;
                continue;
            }

            foreach (string word in SplitCamel(token).Split(' ', StringSplitOptions.RemoveEmptyEntries))
            {
                yield return word.ToLowerInvariant();
            }
        }
    }

    /// <summary>True when the word says only how the file was cut: "bold", "italic", "lightitalic", "webfont".</summary>
    private static bool DescribesTheCut(string word)
    {
        if (word.Length == 0)
        {
            return true;
        }

        string[] tokens = [.. Weights.Select(w => w.Token), .. Noise];
        int at = 0;
        while (at < word.Length)
        {
            string? match = tokens
                .Where(t => word.AsSpan(at).StartsWith(t, StringComparison.Ordinal))
                .OrderByDescending(t => t.Length)
                .FirstOrDefault();
            if (match is null)
            {
                return false;
            }

            at += match.Length;
        }

        return true;
    }

    /// <summary>"BrandSans" → "Brand Sans"; names already spaced are left alone.</summary>
    private static string SplitCamel(string token)
    {
        StringBuilder text = new(token.Length + 4);
        for (int i = 0; i < token.Length; i++)
        {
            if (i > 0 && char.IsUpper(token[i]) && !char.IsUpper(token[i - 1]))
            {
                text.Append(' ');
            }

            text.Append(token[i]);
        }

        return text.ToString();
    }

    private static string Capitalise(string words) => string.Join(' ', words
        .Split(' ', StringSplitOptions.RemoveEmptyEntries)
        .Select(w => w.Length == 1 ? w.ToUpperInvariant() : char.ToUpperInvariant(w[0]) + w[1..]));

    /// <summary>A three-digit weight in the file name, e.g. <c>brand-700.woff2</c>.</summary>
    private static int? Numeric(string lower)
    {
        for (int i = 0; i + 3 <= lower.Length; i++)
        {
            if (char.IsDigit(lower[i]) && char.IsDigit(lower[i + 1]) && char.IsDigit(lower[i + 2])
                && (i == 0 || !char.IsDigit(lower[i - 1]))
                && (i + 3 == lower.Length || !char.IsDigit(lower[i + 3]))
                && int.TryParse(lower.AsSpan(i, 3), NumberStyles.None, CultureInfo.InvariantCulture, out int value)
                && value is >= 100 and <= 900 && value % 100 == 0)
            {
                return value;
            }
        }

        return null;
    }
}
