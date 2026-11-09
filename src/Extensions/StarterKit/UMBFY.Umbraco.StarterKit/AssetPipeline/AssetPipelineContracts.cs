using UMBFY.Umbraco.StarterKit.DesignSystem;
using UMBFY.Umbraco.StarterKit.ThemeEngine;

namespace UMBFY.Umbraco.StarterKit.AssetPipeline;

/// <summary>
/// CSS generation boundary for design-token compilation.
/// </summary>
public interface ICssGenerator
{
    string GenerateCssVariables(IReadOnlyDictionary<string, string> tokens);

    string GenerateFromDesignTokens(DesignTokens tokens);
}

/// <summary>
/// Storage provider abstraction for generated design assets.
/// </summary>
public interface IAssetStorageProvider
{
    Task WriteAsync(string path, Stream content, CancellationToken cancellationToken = default);

    Task<Stream?> OpenReadAsync(string path, CancellationToken cancellationToken = default);

    Task<bool> ExistsAsync(string path, CancellationToken cancellationToken = default);
}

/// <summary>
/// Compiles an effective theme into CSS (tokens + presets + scoped selectors).
/// </summary>
public interface IThemeCssCompiler
{
    CssCompilationResult Compile(EffectiveTheme effective, ThemeCssCompileOptions? options = null);
}

/// <summary>
/// Deterministic CSS optimization / minification.
/// </summary>
public interface ICssOptimizer
{
    string Minify(string css);
}

public sealed record ThemeCssCompileOptions(
    string? ThemeScopeAttributeValue = null,
    bool IncludeButtonPresets = true,
    bool IncludeComponentContracts = true,
    bool Minify = true,
    bool IncludeColorSchemes = true);

public sealed record CssCompilationResult(
    string Css,
    string MinifiedCss,
    string ContentHash,
    long ByteLength,
    string CompilerVersion,
    IReadOnlyList<string> Diagnostics);
