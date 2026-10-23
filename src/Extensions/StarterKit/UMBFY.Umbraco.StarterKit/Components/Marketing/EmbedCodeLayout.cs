namespace UMBFY.Umbraco.StarterKit.Components.Marketing;

/// <summary>Safe Embed (0.97): styles and the frame size choices.</summary>
public static class EmbedLayout
{
    public static readonly IReadOnlyList<string> Variants = ["contained", "wide", "split"];

    /// <summary>Frame shapes (aspect ratios) and fixed heights.</summary>
    public static readonly IReadOnlyList<string> Sizes = ["16-9", "4-3", "1-1", "21-9", "short", "medium", "tall"];

    public static readonly IReadOnlyList<string> Loads = ["click", "auto"];

    public static string Normalize(string? variant) => LayoutIds.Slug(variant) switch
    {
        "centred" or "centered" or "default" => "contained",
        "full-width" or "page-width" => "wide",
        "text-beside" or "side-by-side" or "beside" => "split",
        string id when Variants.Contains(id) => id,
        _ => "contained",
    };

    public static string Size(string? value)
    {
        string id = LayoutIds.Slug(value).Replace(':', '-');
        return Sizes.Contains(id) ? id : "16-9";
    }

    public static string Load(string? value) => LayoutIds.Slug(value) switch
    {
        "auto" or "load-automatically" or "automatically" => "auto",
        _ => "click",
    };

    /// <summary>The CSS aspect-ratio for a shape, or null for the fixed heights.</summary>
    public static string? Ratio(string size) => size switch
    {
        "16-9" => "16 / 9",
        "4-3" => "4 / 3",
        "1-1" => "1 / 1",
        "21-9" => "21 / 9",
        _ => null,
    };
}

/// <summary>Code Block (0.97): styles, languages and the code text rules. Code is only ever shown, never run.</summary>
public static class CodeLayout
{
    public const int MaxLength = 20000;

    public static readonly IReadOnlyList<string> Variants = ["dark", "light", "split"];

    /// <summary>Language ids with their display names (the label above the code, and the <c>language-*</c> class).</summary>
    public static readonly IReadOnlyList<(string Id, string Name)> Languages =
    [
        ("plain", "Plain text"),
        ("html", "HTML"),
        ("css", "CSS"),
        ("javascript", "JavaScript"),
        ("typescript", "TypeScript"),
        ("json", "JSON"),
        ("csharp", "C#"),
        ("razor", "Razor"),
        ("xml", "XML"),
        ("sql", "SQL"),
        ("bash", "Shell"),
        ("powershell", "PowerShell"),
        ("yaml", "YAML"),
        ("python", "Python"),
        ("php", "PHP"),
        ("markdown", "Markdown"),
    ];

    public static string Normalize(string? variant) => LayoutIds.Slug(variant) switch
    {
        "dark-panel" or "default" => "dark",
        "light-panel" => "light",
        "text-beside-code" or "side-by-side" or "beside" => "split",
        string id when Variants.Contains(id) => id,
        _ => "dark",
    };

    public static string Language(string? value)
    {
        string id = LayoutIds.Slug(value) switch
        {
            "c#" or "cs" => "csharp",
            "js" => "javascript",
            "ts" => "typescript",
            "sh" or "shell" => "bash",
            "text" or "" => "plain",
            string other => other,
        };
        return Languages.Any(l => l.Id == id) ? id : "plain";
    }

    public static string LanguageName(string id) => Languages.FirstOrDefault(l => l.Id == id).Name ?? "Plain text";

    /// <summary>
    /// The code as lines: line endings normalised, leading and trailing blank lines removed, indentation kept, at most
    /// <see cref="MaxLength"/> characters.
    /// </summary>
    public static IReadOnlyList<string> Lines(string? code)
    {
        if (string.IsNullOrWhiteSpace(code))
        {
            return [];
        }

        string text = code.Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n');
        if (text.Length > MaxLength)
        {
            text = text[..MaxLength];
        }

        string[] lines = text.Split('\n').Select(l => l.TrimEnd()).ToArray();
        int first = Array.FindIndex(lines, l => l.Length > 0);
        int last = Array.FindLastIndex(lines, l => l.Length > 0);
        return lines[first..(last + 1)];
    }
}
