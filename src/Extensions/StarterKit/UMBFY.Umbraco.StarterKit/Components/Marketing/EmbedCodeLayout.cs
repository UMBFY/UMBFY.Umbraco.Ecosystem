using System.Text.RegularExpressions;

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

/// <summary>
/// HTML Embed (0.101): the frame document, sizes and the hosts the code loads from. The editor's HTML runs only inside
/// a <c>srcdoc</c> frame sandboxed without <c>allow-same-origin</c>, so it has an opaque origin of its own (ADR-0017).
/// </summary>
public static partial class HtmlEmbedLayout
{
    /// <summary>Fit content (default) grows the frame to the widget's height; the rest are Safe Embed's shapes.</summary>
    public static readonly IReadOnlyList<string> Sizes = ["auto", .. EmbedLayout.Sizes];

    public const int MinHeight = 60;

    public const int MaxHeight = 4000;

    /// <summary>Message the frame posts to the page with its content height (read by <c>umbfy-embed.js</c>).</summary>
    public const string HeightMessage = "umbfy:html-embed:height";

    public const string Sandbox = "allow-scripts allow-forms allow-popups allow-popups-to-escape-sandbox";

    public static string Size(string? value)
    {
        string id = LayoutIds.Slug(value).Replace(':', '-');
        return id is "fit" or "fit-content" ? "auto" : Sizes.Contains(id) ? id : "auto";
    }

    /// <summary>
    /// The frame's whole document: the editor's HTML as given, plus a reporter that tells the page the content height
    /// so a Fit content frame needs no inner scrollbar. Links open in a new tab (the frame cannot navigate the page).
    /// </summary>
    public static string Document(string html) =>
        "<!DOCTYPE html><html><head><meta charset=\"utf-8\"><meta name=\"viewport\" content=\"width=device-width, initial-scale=1\">" +
        "<base target=\"_blank\"><style>html,body{margin:0;padding:0;background:transparent}" +
        "body{font-family:system-ui,-apple-system,\"Segoe UI\",Roboto,sans-serif}img,video,iframe{max-width:100%}</style></head><body>" +
        html +
        // The body's own height, not the document's: the document is never shorter than the frame, so measuring it
        // would let a Fit content frame grow but never shrink. Sent again later in case the page's listener
        // (a deferred module) was not ready for the first reports.
        "<script>(function(){var b=document.body;function s(){" +
        "parent.postMessage({type:\"" + HeightMessage + "\",height:Math.ceil(Math.max(b.scrollHeight,b.getBoundingClientRect().height))},\"*\")}" +
        "if(window.ResizeObserver){new ResizeObserver(s).observe(b)}" +
        "addEventListener(\"load\",s);setTimeout(s,500);setTimeout(s,1500);setTimeout(s,4000);s()})();</script></body></html>";

    /// <summary>Hosts the code loads scripts, frames, images or styles from (shown to visitors and editors).</summary>
    public static IReadOnlyList<string> Hosts(string? html)
    {
        if (string.IsNullOrWhiteSpace(html))
        {
            return [];
        }

        List<string> hosts = [];
        foreach (Match m in SourceUrl().Matches(html))
        {
            string host = m.Groups["host"].Value.ToLowerInvariant();
            if (!hosts.Contains(host))
            {
                hosts.Add(host);
            }
        }

        return hosts;
    }

    [GeneratedRegex("\\b(?:src|href)\\s*=\\s*[\"']?(?:https?:)?//(?<host>[a-z0-9.-]+)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, 200)]
    private static partial Regex SourceUrl();
}
