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
        builder.AppendLf();

        // SK-08.12: the built-in colour schemes of this theme (values only; the classes are in the site stylesheet).
        if (options.IncludeColorSchemes)
        {
            int schemes = AppendColorSchemes(builder, tokens, EncodeThemeScope(scope));
            diagnostics.Add($"color-schemes:{schemes}");
        }

        if (options.IncludeButtonPresets)
        {
            AppendButtonPresetCss(builder, ButtonStylePreset.NeutralDefaults);
            diagnostics.Add($"button-presets:{ButtonStylePreset.NeutralDefaults.Count}");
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
        builder.AppendLf("/* UMBFY colour schemes */");
        builder.Append(root).Append('{').Append(ColorSchemes.Declarations(lightSchemes)).AppendLf("}");

        if (tokens.ToFlatDarkTokenMap() is { } darkTokens)
        {
            IReadOnlyDictionary<string, string> dark = TokenReferenceResolver.Resolve(darkTokens, out _);
            string darkDeclarations = ColorSchemes.Declarations(ColorSchemes.Resolve(dark));
            if (darkDeclarations != ColorSchemes.Declarations(lightSchemes))
            {
                builder.Append(root).Append("[data-umbfy-color-scheme=\"dark\"]{").Append(darkDeclarations).AppendLf("}");
                builder.Append("@media (prefers-color-scheme: dark){").Append(root).Append(":not([data-umbfy-color-scheme=\"light\"]){")
                    .Append(darkDeclarations).AppendLf("}}");
            }
        }

        return lightSchemes.Count;
    }

    private static void AppendButtonPresetCss(
        StringBuilder builder,
        IReadOnlyList<ButtonStylePreset> presets)
    {
        builder.AppendLf("/* UMBFY button style presets */");
        builder.AppendLf(".umbfy-btn {");
        builder.AppendLf("  display: inline-flex;");
        builder.AppendLf("  align-items: center;");
        builder.AppendLf("  justify-content: center;");
        builder.AppendLf("  gap: var(--umbfy-space-2, 0.5rem);");
        builder.AppendLf("  border-style: solid;");
        builder.AppendLf("  border-width: 1px;");
        builder.AppendLf("  cursor: pointer;");
        builder.AppendLf("  text-decoration: none;");
        builder.AppendLf("  transition: background-color var(--umbfy-motion-duration-fast, 150ms) var(--umbfy-motion-easing-standard, ease), color var(--umbfy-motion-duration-fast, 150ms) var(--umbfy-motion-easing-standard, ease), border-color var(--umbfy-motion-duration-fast, 150ms) var(--umbfy-motion-easing-standard, ease);");
        builder.AppendLf("}");
        builder.AppendLf(".umbfy-btn:focus-visible {");
        builder.AppendLf("  outline: 2px solid var(--umbfy-focus-ring-color, Highlight);");
        builder.AppendLf("  outline-offset: 2px;");
        builder.AppendLf("}");
        builder.AppendLf(".umbfy-btn:disabled, .umbfy-btn[aria-disabled=\"true\"] {");
        builder.AppendLf("  cursor: not-allowed;");
        builder.AppendLf("  pointer-events: none;");
        builder.AppendLf("}");

        foreach (ButtonStylePreset preset in presets.OrderBy(p => p.Id, StringComparer.Ordinal))
        {
            string variant = SanitizeCssIdent(preset.Variant);
            string prefix = "--umbfy-button-" + variant;
            builder.Append('.').Append("umbfy-btn--").Append(variant).AppendLf(" {");
            builder.Append("  ").Append(prefix).Append("-background: var(--").Append(CssVariableGenerator.ToCssName(preset.BackgroundTokenId)).AppendLf(");");
            builder.Append("  ").Append(prefix).Append("-foreground: var(--").Append(CssVariableGenerator.ToCssName(preset.ForegroundTokenId)).AppendLf(");");
            builder.Append("  ").Append(prefix).Append("-border: var(--").Append(CssVariableGenerator.ToCssName(preset.BorderTokenId)).AppendLf(");");
            builder.Append("  background: var(").Append(prefix).AppendLf("-background);");
            builder.Append("  color: var(").Append(prefix).AppendLf("-foreground);");
            builder.Append("  border-color: var(").Append(prefix).AppendLf("-border);");
            builder.Append("  border-radius: var(--").Append(CssVariableGenerator.ToCssName(MapRadius(preset.BorderRadius))).AppendLf(");");
            builder.Append("  gap: var(--").Append(CssVariableGenerator.ToCssName(preset.IconGapTokenId)).AppendLf(");");
            builder.AppendLf("}");
            builder.Append('.').Append("umbfy-btn--").Append(variant).AppendLf(":hover {");
            builder.Append("  background: var(--").Append(CssVariableGenerator.ToCssName(preset.HoverBackgroundTokenId)).AppendLf(");");
            builder.Append("  color: var(--").Append(CssVariableGenerator.ToCssName(preset.HoverForegroundTokenId)).AppendLf(");");
            builder.AppendLf("}");
            builder.Append('.').Append("umbfy-btn--").Append(variant).AppendLf(":active {");
            builder.Append("  background: var(--").Append(CssVariableGenerator.ToCssName(preset.ActiveBackgroundTokenId)).AppendLf(");");
            builder.AppendLf("}");
            builder.Append('.').Append("umbfy-btn--").Append(variant).AppendLf(":disabled,");
            builder.Append('.').Append("umbfy-btn--").Append(variant).AppendLf("[aria-disabled=\"true\"] {");
            builder.Append("  background: var(--").Append(CssVariableGenerator.ToCssName(preset.DisabledBackgroundTokenId)).AppendLf(");");
            builder.Append("  color: var(--").Append(CssVariableGenerator.ToCssName(preset.DisabledForegroundTokenId)).AppendLf(");");
            builder.AppendLf("}");
        }
    }

    private static void AppendComponentContractCss(
        StringBuilder builder,
        IReadOnlyDictionary<string, ComponentAppearanceSettings> presets)
    {
        builder.AppendLf("/* UMBFY component appearance contracts */");
        builder.AppendLf(".umbfy-component {");
        builder.AppendLf("  box-sizing: border-box;");
        builder.AppendLf("}");

        foreach (KeyValuePair<string, ComponentAppearanceSettings> pair in
                 presets.OrderBy(p => p.Key, StringComparer.Ordinal))
        {
            string layout = SanitizeCssIdent(pair.Value.LayoutPreset ?? "default");
            // padding-block (not the padding shorthand) so site-css horizontal rules and later
            // umbfy-site.css component chrome stay intact — the shorthand was crushing Hero to space-6.
            builder.Append(".umbfy-component--").Append(layout).AppendLf(" {");
            builder.Append("  background: var(--").Append(CssVariableGenerator.ToCssName(pair.Value.BackgroundTokenId)).AppendLf(");");
            builder.Append("  color: var(--").Append(CssVariableGenerator.ToCssName(pair.Value.TextTokenId)).AppendLf(");");
            builder.Append("  padding-block: var(--").Append(CssVariableGenerator.ToCssName(pair.Value.PaddingTokenId)).AppendLf(");");
            if (pair.Value.BorderRadius is BorderRadiusPreset radius)
            {
                builder.Append("  border-radius: var(--").Append(CssVariableGenerator.ToCssName(MapRadius(radius))).AppendLf(");");
            }

            builder.AppendLf("}");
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
