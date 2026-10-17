using System.Diagnostics;
using System.Text;
using System.Text.RegularExpressions;
using UMBFY.Umbraco.StarterKit.DesignSystem;
using UMBFY.Umbraco.StarterKit.ThemeEngine;
using UMBFY.Umbraco.StarterKit.ThemeEngine.Designer;

namespace UMBFY.Umbraco.StarterKit.AssetPipeline.Compilation;

/// <summary>
/// Production theme CSS compiler — wraps <see cref="ICssGenerator"/> with scoping,
/// button/component preset rules, optimization, and content hashing.
/// </summary>
public sealed class ThemeCssCompiler : IThemeCssCompiler
{
    public const string CompilerVersion = "2";

    private static readonly Regex SafeThemeScope = new(
        "^[a-zA-Z0-9][a-zA-Z0-9._-]{0,127}$",
        RegexOptions.CultureInvariant | RegexOptions.Compiled);

    private readonly ICssGenerator _cssGenerator;
    private readonly ICssOptimizer _optimizer;
    private readonly AssetPipelineDiagnostics _diagnostics;

    public ThemeCssCompiler(
        ICssGenerator cssGenerator,
        ICssOptimizer optimizer,
        AssetPipelineDiagnostics diagnostics)
    {
        _cssGenerator = cssGenerator;
        _optimizer = optimizer;
        _diagnostics = diagnostics;
    }

    public CssCompilationResult Compile(EffectiveTheme effective, ThemeCssCompileOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(effective);
        options ??= new ThemeCssCompileOptions();
        Stopwatch sw = Stopwatch.StartNew();
        List<string> diagnostics = [];

        DesignTokens tokens = effective.Tokens;
        string baseCss = _cssGenerator.GenerateFromDesignTokens(tokens);
        diagnostics.Add("tokens-generated");

        string scope = options.ThemeScopeAttributeValue ?? effective.ThemeId;
        string scopedCss = ApplyThemeScope(baseCss, scope, diagnostics);
        StringBuilder builder = new(scopedCss);
        builder.AppendLine();

        // SK-08.12: the built-in colour schemes of this theme (values only; the classes are in the site stylesheet).
        if (options.IncludeColorSchemes)
        {
            int schemes = AppendColorSchemes(builder, tokens, EncodeThemeScope(scope));
            diagnostics.Add($"color-schemes:{schemes}");
        }

        if (options.IncludeButtonPresets)
        {
            AppendButtonPresetCss(builder, effective.ButtonPresets);
            diagnostics.Add($"button-presets:{effective.ButtonPresets.Count}");
        }

        if (options.IncludeComponentContracts)
        {
            AppendComponentContractCss(builder, effective.ComponentPresets);
            diagnostics.Add($"component-contracts:{effective.ComponentPresets.Count}");
        }

        string readable = NormalizeNewlines(builder.ToString());
        ValidateCssShape(readable);

        string minified = options.Minify ? _optimizer.Minify(readable) : readable;
        byte[] bytes = Encoding.UTF8.GetBytes(minified);
        string hash = CssContentHasher.ComputeSha256Hex(bytes);

        sw.Stop();
        _diagnostics.RecordCompilation(sw.Elapsed, bytes.LongLength, success: true);

        return new CssCompilationResult(
            Css: readable,
            MinifiedCss: minified,
            ContentHash: hash,
            ByteLength: bytes.LongLength,
            CompilerVersion: CompilerVersion,
            Diagnostics: diagnostics);
    }

    internal static string EncodeThemeScope(string themeId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(themeId);
        string trimmed = themeId.Trim();
        if (!SafeThemeScope.IsMatch(trimmed))
        {
            throw new InvalidOperationException(
                $"Theme id '{themeId}' cannot be used as a CSS scope attribute value.");
        }

        return trimmed;
    }

    private static string ApplyThemeScope(string css, string themeId, List<string> diagnostics)
    {
        string scope = EncodeThemeScope(themeId);
        string scopedRoot = $"[data-umbfy-theme=\"{scope}\"]";
        diagnostics.Add($"scope:{scope}");

        // Rewrite top-level :root selectors to the theme scope attribute for multi-site isolation.
        // Nested/indented :root inside media queries are rewritten the same way.
        return css
            .Replace(":root:not([data-umbfy-color-scheme=\"light\"])",
                scopedRoot + ":not([data-umbfy-color-scheme=\"light\"])",
                StringComparison.Ordinal)
            .Replace(":root", scopedRoot, StringComparison.Ordinal);
    }

    private static int AppendColorSchemes(StringBuilder builder, DesignTokens tokens, string scope)
    {
        IReadOnlyDictionary<string, string> light = TokenReferenceResolver.Resolve(tokens.ToFlatTokenMap(), out _);
        IReadOnlyList<ResolvedColorScheme> lightSchemes = ColorSchemes.Resolve(light);
        string root = $"[data-umbfy-theme=\"{scope}\"]";
        builder.AppendLine("/* UMBFY colour schemes */");
        builder.Append(root).Append('{').Append(ColorSchemes.Declarations(lightSchemes)).AppendLine("}");

        if (tokens.ToFlatDarkTokenMap() is { } darkTokens)
        {
            IReadOnlyDictionary<string, string> dark = TokenReferenceResolver.Resolve(darkTokens, out _);
            string darkDeclarations = ColorSchemes.Declarations(ColorSchemes.Resolve(dark));
            if (darkDeclarations != ColorSchemes.Declarations(lightSchemes))
            {
                builder.Append(root).Append("[data-umbfy-color-scheme=\"dark\"]{").Append(darkDeclarations).AppendLine("}");
                builder.Append("@media (prefers-color-scheme: dark){").Append(root).Append(":not([data-umbfy-color-scheme=\"light\"]){")
                    .Append(darkDeclarations).AppendLine("}}");
            }
        }

        return lightSchemes.Count;
    }

    private static void AppendButtonPresetCss(
        StringBuilder builder,
        IReadOnlyDictionary<string, ButtonStylePreset> presets)
    {
        builder.AppendLine("/* UMBFY button style presets */");
        builder.AppendLine(".umbfy-btn {");
        builder.AppendLine("  display: inline-flex;");
        builder.AppendLine("  align-items: center;");
        builder.AppendLine("  justify-content: center;");
        builder.AppendLine("  gap: var(--umbfy-space-2, 0.5rem);");
        builder.AppendLine("  border-style: solid;");
        builder.AppendLine("  border-width: 1px;");
        builder.AppendLine("  cursor: pointer;");
        builder.AppendLine("  text-decoration: none;");
        builder.AppendLine("  transition: background-color var(--umbfy-motion-duration-fast, 150ms) var(--umbfy-motion-easing-standard, ease), color var(--umbfy-motion-duration-fast, 150ms) var(--umbfy-motion-easing-standard, ease), border-color var(--umbfy-motion-duration-fast, 150ms) var(--umbfy-motion-easing-standard, ease);");
        builder.AppendLine("}");
        builder.AppendLine(".umbfy-btn:focus-visible {");
        builder.AppendLine("  outline: 2px solid var(--umbfy-focus-ring-color, Highlight);");
        builder.AppendLine("  outline-offset: 2px;");
        builder.AppendLine("}");
        builder.AppendLine(".umbfy-btn:disabled, .umbfy-btn[aria-disabled=\"true\"] {");
        builder.AppendLine("  cursor: not-allowed;");
        builder.AppendLine("  pointer-events: none;");
        builder.AppendLine("}");

        foreach (ButtonStylePreset preset in presets.Values.OrderBy(p => p.Id, StringComparer.Ordinal))
        {
            string variant = SanitizeCssIdent(preset.Variant);
            string prefix = "--umbfy-button-" + variant;
            builder.Append('.').Append("umbfy-btn--").Append(variant).AppendLine(" {");
            builder.Append("  ").Append(prefix).Append("-background: var(--").Append(CssVariableGenerator.ToCssName(preset.BackgroundTokenId)).AppendLine(");");
            builder.Append("  ").Append(prefix).Append("-foreground: var(--").Append(CssVariableGenerator.ToCssName(preset.ForegroundTokenId)).AppendLine(");");
            builder.Append("  ").Append(prefix).Append("-border: var(--").Append(CssVariableGenerator.ToCssName(preset.BorderTokenId)).AppendLine(");");
            builder.Append("  background: var(").Append(prefix).AppendLine("-background);");
            builder.Append("  color: var(").Append(prefix).AppendLine("-foreground);");
            builder.Append("  border-color: var(").Append(prefix).AppendLine("-border);");
            builder.Append("  border-radius: var(--").Append(CssVariableGenerator.ToCssName(MapRadius(preset.BorderRadius))).AppendLine(");");
            builder.Append("  gap: var(--").Append(CssVariableGenerator.ToCssName(preset.IconGapTokenId)).AppendLine(");");
            builder.AppendLine("}");
            builder.Append('.').Append("umbfy-btn--").Append(variant).AppendLine(":hover {");
            builder.Append("  background: var(--").Append(CssVariableGenerator.ToCssName(preset.HoverBackgroundTokenId)).AppendLine(");");
            builder.Append("  color: var(--").Append(CssVariableGenerator.ToCssName(preset.HoverForegroundTokenId)).AppendLine(");");
            builder.AppendLine("}");
            builder.Append('.').Append("umbfy-btn--").Append(variant).AppendLine(":active {");
            builder.Append("  background: var(--").Append(CssVariableGenerator.ToCssName(preset.ActiveBackgroundTokenId)).AppendLine(");");
            builder.AppendLine("}");
            builder.Append('.').Append("umbfy-btn--").Append(variant).AppendLine(":disabled,");
            builder.Append('.').Append("umbfy-btn--").Append(variant).AppendLine("[aria-disabled=\"true\"] {");
            builder.Append("  background: var(--").Append(CssVariableGenerator.ToCssName(preset.DisabledBackgroundTokenId)).AppendLine(");");
            builder.Append("  color: var(--").Append(CssVariableGenerator.ToCssName(preset.DisabledForegroundTokenId)).AppendLine(");");
            builder.AppendLine("}");
        }
    }

    private static void AppendComponentContractCss(
        StringBuilder builder,
        IReadOnlyDictionary<string, ComponentAppearanceSettings> presets)
    {
        builder.AppendLine("/* UMBFY component appearance contracts */");
        builder.AppendLine(".umbfy-component {");
        builder.AppendLine("  box-sizing: border-box;");
        builder.AppendLine("}");

        foreach (KeyValuePair<string, ComponentAppearanceSettings> pair in
                 presets.OrderBy(p => p.Key, StringComparer.Ordinal))
        {
            string layout = SanitizeCssIdent(pair.Value.LayoutPreset ?? "default");
            // padding-block (not the padding shorthand) so site-css horizontal rules and later
            // umbfy-site.css component chrome stay intact — the shorthand was crushing Hero to space-6.
            builder.Append(".umbfy-component--").Append(layout).AppendLine(" {");
            builder.Append("  background: var(--").Append(CssVariableGenerator.ToCssName(pair.Value.BackgroundTokenId)).AppendLine(");");
            builder.Append("  color: var(--").Append(CssVariableGenerator.ToCssName(pair.Value.TextTokenId)).AppendLine(");");
            builder.Append("  padding-block: var(--").Append(CssVariableGenerator.ToCssName(pair.Value.PaddingTokenId)).AppendLine(");");
            if (pair.Value.BorderRadius is BorderRadiusPreset radius)
            {
                builder.Append("  border-radius: var(--").Append(CssVariableGenerator.ToCssName(MapRadius(radius))).AppendLine(");");
            }

            builder.AppendLine("}");
        }
    }

    private static string MapRadius(BorderRadiusPreset preset) =>
        preset switch
        {
            BorderRadiusPreset.None => DesignTokenIds.RadiusNone,
            BorderRadiusPreset.Small => DesignTokenIds.RadiusSmall,
            BorderRadiusPreset.Medium => DesignTokenIds.RadiusMedium,
            BorderRadiusPreset.Large => DesignTokenIds.RadiusLarge,
            BorderRadiusPreset.ExtraLarge => DesignTokenIds.RadiusExtraLarge,
            BorderRadiusPreset.Pill => DesignTokenIds.RadiusPill,
            _ => DesignTokenIds.RadiusMedium,
        };

    private static string SanitizeCssIdent(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new InvalidOperationException("CSS identifier must not be empty.");
        }

        char[] buffer = new char[value.Length];
        int n = 0;
        foreach (char c in value.Trim().ToLowerInvariant())
        {
            if (char.IsAsciiLetterOrDigit(c) || c is '-' or '_')
            {
                buffer[n++] = c;
            }
            else if (c is '.' or ' ')
            {
                buffer[n++] = '-';
            }
        }

        if (n == 0)
        {
            throw new InvalidOperationException($"CSS identifier '{value}' is unsafe.");
        }

        return new string(buffer, 0, n);
    }

    private static string NormalizeNewlines(string css) =>
        css.Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n');

    private static void ValidateCssShape(string css)
    {
        if (css.Contains("<script", StringComparison.OrdinalIgnoreCase) ||
            css.Contains("javascript:", StringComparison.OrdinalIgnoreCase) ||
            css.Contains("expression(", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("Generated CSS rejected: potentially unsafe content.");
        }

        int open = 0;
        bool inString = false;
        char delim = '\0';
        for (int i = 0; i < css.Length; i++)
        {
            char c = css[i];
            if (inString)
            {
                if (c == '\\' && i + 1 < css.Length)
                {
                    i++;
                    continue;
                }

                if (c == delim)
                {
                    inString = false;
                }

                continue;
            }

            if (c is '"' or '\'')
            {
                inString = true;
                delim = c;
                continue;
            }

            if (c == '{')
            {
                open++;
            }
            else if (c == '}')
            {
                open--;
                if (open < 0)
                {
                    throw new InvalidOperationException("Generated CSS has unbalanced braces.");
                }
            }
        }

        if (open != 0)
        {
            throw new InvalidOperationException("Generated CSS has unbalanced braces.");
        }
    }
}
