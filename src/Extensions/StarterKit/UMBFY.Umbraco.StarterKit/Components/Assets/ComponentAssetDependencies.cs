namespace UMBFY.Umbraco.StarterKit.Components.Assets;

/// <summary>
/// Resolves and deduplicates the asset dependency keys of rendered components. The theme stylesheet itself
/// is linked by the page layout (UmbfyHeadAsync), not per component.
/// </summary>
public interface IComponentAssetDependencyResolver
{
    Task<ComponentAssetSet> ResolveAsync(
        string siteScopeId,
        IEnumerable<IComponentDescriptor> components,
        CancellationToken cancellationToken = default);
}

public sealed record ComponentAssetSet(IReadOnlyList<string> DependencyKeys);

public sealed class ComponentAssetDependencyResolver : IComponentAssetDependencyResolver
{
    public Task<ComponentAssetSet> ResolveAsync(
        string siteScopeId,
        IEnumerable<IComponentDescriptor> components,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(siteScopeId);
        string[] keys = components
            .SelectMany(c => c.RequiredAssetDependencies)
            .Distinct(StringComparer.Ordinal)
            .Order(StringComparer.Ordinal)
            .ToArray();
        return Task.FromResult(new ComponentAssetSet(keys));
    }
}
