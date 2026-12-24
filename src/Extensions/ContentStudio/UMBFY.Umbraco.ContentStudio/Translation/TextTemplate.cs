using System.Net;
using System.Text;
using System.Text.RegularExpressions;

namespace UMBFY.Umbraco.ContentStudio.Translation;

/// <summary>A piece of text sent for translation. Pieces without words are kept as they are.</summary>
internal sealed record TextPart(string Text, bool HasWords);

/// <summary>
/// Splits a text into parts and hides its HTML from the AI. Tags become numbers such as <c>&lt;1&gt;</c>, and the
/// original tags are put back afterwards, so links, images, attributes and structure cannot change.
/// </summary>
internal sealed partial class TextTemplate
{
    private static readonly HashSet<string> VoidTags = new(StringComparer.OrdinalIgnoreCase)
    {
        "area", "base", "br", "col", "embed", "hr", "img", "input", "link", "meta", "source", "track", "wbr",
    };

    private static readonly HashSet<string> InlineTags = new(StringComparer.OrdinalIgnoreCase)
    {
        "a", "abbr", "b", "bdi", "bdo", "br", "cite", "code", "data", "del", "dfn", "em", "i", "img", "ins", "kbd", "mark", "q",
        "s", "samp", "small", "span", "strong", "sub", "sup", "time", "u", "var", "wbr",
    };

    private readonly Dictionary<int, Token> _tokens = [];
    private readonly bool _html;

    private TextTemplate(bool html) => _html = html;

    public IReadOnlyList<TextPart> Parts { get; private set; } = [];

    public static TextTemplate Plain(string text)
    {
        // Paragraphs are separate parts, so a long text does not have to fit in one answer.
        return new TextTemplate(html: false)
        {
            Parts = [.. ParagraphBreaks().Split(text).Where(p => p.Length > 0).Select(p => new TextPart(p, HasLetters(p)))],
        };
    }

    /// <summary>Every line is its own part, so the number of lines cannot change.</summary>
    public static TextTemplate Lines(string text) => new(html: false)
    {
        Parts = [.. LineBreaks().Split(text).Where(p => p.Length > 0).Select(p => new TextPart(p, HasLetters(p)))],
    };

    public static TextTemplate Html(string markup)
    {
        // Markup that is not well formed keeps every tag in its original place.
        var template = new TextTemplate(html: true);
        if (!template.TryParse(markup, nested: true))
            template.TryParse(markup, nested: false);
        return template;
    }

    /// <summary>Puts the original tags back into one translated part. Returns null when the answer cannot be used.</summary>
    public string? Restore(int part, string translated, out string? problem)
    {
        ArgumentNullException.ThrowIfNull(translated);
        string source = Parts[part].Text;
        problem = null;
        if (string.IsNullOrWhiteSpace(translated))
            return Refuse("is empty", out problem);

        string text = Spaced(source, translated.Trim());
        return _html ? RestoreTags(source, text, out problem) : text;
    }

    private string? RestoreTags(string source, string translated, out string? problem)
    {
        problem = null;
        List<int> expected = [.. TokenMarks().Matches(source).Where(m => m.Groups[1].Length == 0).Select(Number)];
        var seen = new List<int>();
        var open = new Stack<int>();
        var output = new StringBuilder(translated.Length * 2);
        int position = 0;
        foreach (Match mark in TokenMarks().Matches(translated))
        {
            if (!AppendText(translated[position..mark.Index]))
                return Refuse("contains HTML that is not in the original", out problem);
            position = mark.Index + mark.Length;

            int id = Number(mark);
            if (!expected.Contains(id))
                return Refuse($"contains the unknown mark <{id}>", out problem);
            Token token = _tokens[id];
            if (mark.Groups[1].Length > 0)
            {
                if (!open.TryPop(out int last) || last != id)
                    return Refuse($"closes <{id}> in the wrong place", out problem);
                output.Append(token.Close);
                continue;
            }

            int parent = open.Count > 0 ? open.Peek() : 0;
            if (seen.Contains(id) || parent != token.Parent || (mark.Groups[3].Length > 0) != (token.Close is null))
                return Refuse($"does not use <{id}> as in the original", out problem);
            seen.Add(id);
            output.Append(token.Open);
            if (token.Close is not null)
                open.Push(id);
        }

        if (!AppendText(translated[position..]))
            return Refuse("contains HTML that is not in the original", out problem);
        if (open.Count > 0 || seen.Count != expected.Count)
            return Refuse($"must contain every mark once: {string.Join(' ', expected.Select(id => $"<{id}>"))}", out problem);

        // Words such as links may move within a sentence. Paragraphs, list items and cells may not.
        if (!seen.Where(id => !_tokens[id].Inline).SequenceEqual(expected.Where(id => !_tokens[id].Inline)))
            return Refuse("changes the order of the paragraphs", out problem);
        return output.ToString();

        bool AppendText(string value)
        {
            if (AnyTag().IsMatch(value))
                return false;
            output.Append(Encode(value));
            return true;
        }
    }

    private bool TryParse(string markup, bool nested)
    {
        _tokens.Clear();
        var parts = new List<TextPart>();
        var open = new Stack<(int Id, string Name)>();
        var current = new StringBuilder();
        bool words = false;
        int position = 0;
        foreach (Match tag in Tags().Matches(markup))
        {
            Append(markup[position..tag.Index]);
            position = tag.Index + tag.Length;
            string name = tag.Groups["name"].Value;
            bool inline = InlineTags.Contains(name);
            bool closing = tag.Groups["close"].Length > 0;
            bool single = !nested || tag.Groups["name"].Length == 0 || tag.Value.EndsWith("/>", StringComparison.Ordinal) || VoidTags.Contains(name);

            if (nested && closing)
            {
                if (!open.TryPeek(out (int Id, string Name) last) || !string.Equals(last.Name, name, StringComparison.OrdinalIgnoreCase))
                    return false;
                open.Pop();
                _tokens[last.Id] = _tokens[last.Id] with { Close = tag.Value };
                current.Append("</").Append(last.Id).Append('>');
            }
            else
            {
                int id = _tokens.Count + 1;
                _tokens[id] = new Token(tag.Value, null, open.Count > 0 ? open.Peek().Id : 0, nested && inline);
                current.Append('<').Append(id).Append(single ? "/>" : ">");
                if (!single)
                    open.Push((id, name));
            }

            if (nested && !inline && open.Count == 0)
                Finish();
        }

        Append(markup[position..]);
        Finish();
        Parts = parts;
        return open.Count == 0;

        void Append(string text)
        {
            words |= HasLetters(WebUtility.HtmlDecode(text));
            current.Append(WebUtility.HtmlDecode(text).Replace("<", "&lt;", StringComparison.Ordinal).Replace(">", "&gt;", StringComparison.Ordinal));
        }

        void Finish()
        {
            if (current.Length > 0)
                parts.Add(new TextPart(current.ToString(), words));
            current.Clear();
            words = false;
        }
    }

    /// <summary>The part exactly as it was, for parts that are not translated.</summary>
    public string Original(int part) => _html ? RestoreTags(Parts[part].Text, Parts[part].Text, out _) ?? string.Empty : Parts[part].Text;

    internal static bool HasLetters(string text) => text.Any(char.IsLetter);

    private static string? Refuse(string reason, out string? problem)
    {
        problem = reason;
        return null;
    }

    private static string Spaced(string source, string text)
    {
        int start = source.Length - source.TrimStart().Length;
        int end = source.TrimEnd().Length;
        return start >= end ? text : source[..start] + text + source[end..];
    }

    private static string Encode(string text) => WebUtility.HtmlDecode(text)
        .Replace("&", "&amp;", StringComparison.Ordinal)
        .Replace("<", "&lt;", StringComparison.Ordinal)
        .Replace(">", "&gt;", StringComparison.Ordinal)
        .Replace("\u00A0", "&nbsp;", StringComparison.Ordinal);

    private static int Number(Match mark) => int.TryParse(mark.Groups[2].Value, out int id) ? id : 0;

    private sealed record Token(string Open, string? Close, int Parent, bool Inline);

    // Scripts, styles and comments are one opaque piece. Quoted attribute values may contain ">".
    [GeneratedRegex("""<!--.*?-->|<(?:script|style)\b.*?</(?:script|style)\s*>|<(?<close>/?)(?<name>[a-z][a-z0-9:-]*)(?:[^>"']|"[^"]*"|'[^']*')*>""", RegexOptions.IgnoreCase | RegexOptions.Singleline)]
    private static partial Regex Tags();

    [GeneratedRegex(@"<(/?)(\d{1,6})(/?)>")]
    private static partial Regex TokenMarks();

    [GeneratedRegex("</?[a-z][^>]*>", RegexOptions.IgnoreCase)]
    private static partial Regex AnyTag();

    [GeneratedRegex(@"(\r?\n[ \t]*\r?\n\s*)")]
    private static partial Regex ParagraphBreaks();

    [GeneratedRegex(@"(\r?\n)")]
    private static partial Regex LineBreaks();
}
