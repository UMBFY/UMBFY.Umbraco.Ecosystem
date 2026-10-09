using System.Text;

namespace UMBFY.Umbraco.StarterKit.AssetPipeline.Compilation;

/// <summary>
/// Deterministic CSS minifier that preserves custom properties, strings, URLs, and cascade order.
/// Avoids naive regex replacement of CSS values.
/// </summary>
public sealed class CssOptimizer : ICssOptimizer
{
    public string Minify(string css)
    {
        ArgumentNullException.ThrowIfNull(css);
        if (css.Length == 0)
        {
            return css;
        }

        StringBuilder output = new(css.Length);
        bool inString = false;
        char stringDelimiter = '\0';
        bool inComment = false;
        bool preserveComment = false;
        StringBuilder commentBuffer = new();

        // Inside functions such as calc()/clamp()/min(), "+" and "-" are arithmetic operators that
        // REQUIRE surrounding whitespace; stripping it makes the whole declaration invalid.
        int parenDepth = 0;

        for (int i = 0; i < css.Length; i++)
        {
            char c = css[i];
            char next = i + 1 < css.Length ? css[i + 1] : '\0';

            if (inComment)
            {
                commentBuffer.Append(c);
                if (c == '*' && next == '/')
                {
                    commentBuffer.Append('/');
                    i++;
                    string comment = commentBuffer.ToString();
                    if (preserveComment)
                    {
                        output.Append(comment);
                    }

                    commentBuffer.Clear();
                    inComment = false;
                    preserveComment = false;
                }

                continue;
            }

            if (inString)
            {
                output.Append(c);
                if (c == '\\' && next != '\0')
                {
                    output.Append(next);
                    i++;
                    continue;
                }

                if (c == stringDelimiter)
                {
                    inString = false;
                }

                continue;
            }

            if (c is '"' or '\'')
            {
                inString = true;
                stringDelimiter = c;
                output.Append(c);
                continue;
            }

            if (c == '/' && next == '*')
            {
                inComment = true;
                commentBuffer.Clear();
                commentBuffer.Append("/*");
                i++;
                // Preserve license / important notices
                int peek = i + 1;
                preserveComment = peek < css.Length && (css[peek] == '!' || StartsWithLicense(css, peek));
                continue;
            }

            if (c is '\r' or '\n' or '\t')
            {
                // Collapse to a single space only when it separates tokens.
                if (output.Length > 0 && !char.IsWhiteSpace(output[^1]) && NeedsSpaceBefore(next))
                {
                    output.Append(' ');
                }

                continue;
            }

            if (c == ' ')
            {
                if (output.Length == 0 || char.IsWhiteSpace(output[^1]))
                {
                    continue;
                }

                if (parenDepth > 0 && (output[^1] is '+' or '-' || next is '+' or '-'))
                {
                    output.Append(' ');
                    continue;
                }

                if (IsCssDelimiter(output[^1]) || IsCssDelimiter(next))
                {
                    continue;
                }

                output.Append(' ');
                continue;
            }

            if (c == '(')
            {
                parenDepth++;
            }
            else if (c == ')' && parenDepth > 0)
            {
                parenDepth--;
            }

            // Drop space before/after common delimiters already handled; keep semicolon/brace tight.
            if (c is '{' or '}' or ';' or ':' or ',')
            {
                TrimTrailingSpace(output);
                output.Append(c);
                continue;
            }

            output.Append(c);
        }

        return output.ToString().Trim();
    }

    private static bool StartsWithLicense(string css, int index)
    {
        ReadOnlySpan<char> span = css.AsSpan(index);
        return span.StartsWith("license", StringComparison.OrdinalIgnoreCase) ||
               span.StartsWith(" copyright", StringComparison.OrdinalIgnoreCase) ||
               span.StartsWith("copyright", StringComparison.OrdinalIgnoreCase);
    }

    private static bool NeedsSpaceBefore(char next) =>
        next != '\0' && !IsCssDelimiter(next) && !char.IsWhiteSpace(next);

    private static bool IsCssDelimiter(char c) =>
        c is '{' or '}' or ';' or ':' or ',' or '(' or ')' or '>' or '+' or '~' or '/';

    private static void TrimTrailingSpace(StringBuilder builder)
    {
        while (builder.Length > 0 && builder[^1] == ' ')
        {
            builder.Length--;
        }
    }
}
