namespace UMBFY.Umbraco.StarterKit.Components;

/// <summary>
/// 0.104 (#438): registers components the way the package always has, adding each component's registered custom
/// layouts as it goes. It stands in front of the real registry only while the built-ins register, so nothing else
/// has to know that a component's layout list can grow.
/// </summary>
internal sealed class VariantExtendingRegistry : IComponentRegistry
{
    private readonly IComponentRegistry _inner;
    private readonly IReadOnlyDictionary<string, IReadOnlyList<CustomComponentVariant>> _added;

    internal VariantExtendingRegistry(
        IComponentRegistry inner,
        IReadOnlyDictionary<string, IReadOnlyList<CustomComponentVariant>> added)
    {
        _inner = inner;
        _added = added;
    }

    public void Register(IComponentDescriptor component)
    {
        ArgumentNullException.ThrowIfNull(component);
        _inner.Register(
            _added.TryGetValue(component.Id, out IReadOnlyList<CustomComponentVariant>? extra)
                ? CustomComponentVariants.Extend(component, extra)
                : component);
    }

    public bool TryGet(string componentId, out IComponentDescriptor? component) => _inner.TryGet(componentId, out component);

    public IComponentDescriptor GetRequired(string componentId) => _inner.GetRequired(componentId);

    public IReadOnlyCollection<IComponentDescriptor> GetAll() => _inner.GetAll();
}
