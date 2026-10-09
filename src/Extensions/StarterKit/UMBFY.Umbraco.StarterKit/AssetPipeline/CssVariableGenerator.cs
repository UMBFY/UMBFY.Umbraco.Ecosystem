using System.Text;

namespace UMBFY.Umbraco.StarterKit.AssetPipeline;

/// <summary>
/// Minimal CSS custom-property generator used to validate the asset pipeline boundary.
/// Full design-token compiler belongs to later phases.
/// </summary>
public sealed class CssVariableGenerator : ICssGenerator
{
    public string GenerateCssVariables(IReadOnlyDictionary<string, string> tokens)
    {
        ArgumentNullException.ThrowIfNull(tokens);

        StringBuilder builder = new();
        builder.AppendLine(":root {");
        foreach (KeyValuePair<string, string> token in tokens.OrderBy(pair => pair.Key, StringComparer.Ordinal))
        {
            string cssName = "--" + token.Key.Replace('.', '-');
            builder.Append("  ").Append(cssName).Append(": ").Append(token.Value).AppendLine(";");
        }

        builder.AppendLine("}");
        return builder.ToString();
    }
}
