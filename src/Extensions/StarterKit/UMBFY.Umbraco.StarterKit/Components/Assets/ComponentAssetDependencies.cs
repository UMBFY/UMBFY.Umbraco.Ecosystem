using UMBFY.Umbraco.StarterKit.AssetPipeline;

namespace UMBFY.Umbraco.StarterKit.Components.Assets;

/// <summary>
/// Resolves and deduplicates CSS asset dependencies for rendered components.
/// </summary>
public interface IComponentAssetDependencyResolver
{
    Task<ComponentAssetSet> ResolveAsync(
        string siteScopeId,
        IEnumerable<IComponentDescriptor> components,
        CancellationToken cancellationToken = default);
}

public sealed record ComponentAssetSet(
    ThemeStylesheetReference? ThemeStylesheet,
    IReadOnlyList<string> DependencyKeys,
    IReadOnlyList<string> PublicUrls);

public sealed class ComponentAssetDependencyResolver : IComponentAssetDependencyResolver
{
    private readonly IThemeAssetResolver _themeAssets;

    public ComponentAssetDependencyResolver(IThemeAssetResolver themeAssets)
    {
        _themeAssets = themeAssets;
    }

    public async Task<ComponentAssetSet> ResolveAsync(
        string siteScopeId,
        IEnumerable<IComponentDescriptor> components,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(siteScopeId);
        HashSet<string> keys = new(StringComparer.Ordinal);
        foreach (IComponentDescriptor component in components)
        {
            foreach (string dep in component.RequiredAssetDependencies)
            {
                keys.Add(dep);
            }
        }

        ThemeStylesheetReference? stylesheet = null;
        List<string> urls = [];
        if (keys.Contains("theme-css"))
        {
            stylesheet = await _themeAssets.ResolvePublishedAsync(siteScopeId, cancellationToken)
                .ConfigureAwait(false);
            if (stylesheet is not null)
            {
                urls.Add(stylesheet.PublicUrl);
            }
        }

        // Component-specific CSS keys are reserved for future lazy sheets; theme CSS covers SK-05.
        return new ComponentAssetSet(
            stylesheet,
            keys.OrderBy(k => k, StringComparer.Ordinal).ToArray(),
            urls.Distinct(StringComparer.Ordinal).ToArray());
    }
}
