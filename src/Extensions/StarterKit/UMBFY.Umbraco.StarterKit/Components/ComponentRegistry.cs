using System.Collections.Concurrent;

namespace UMBFY.Umbraco.StarterKit.Components;

/// <summary>
/// In-memory component registry with duplicate-id validation.
/// </summary>
public sealed class ComponentRegistry : IComponentRegistry
{
    private readonly ConcurrentDictionary<string, IComponentDescriptor> _components =
        new(StringComparer.Ordinal);

    public void Register(IComponentDescriptor component)
    {
        ArgumentNullException.ThrowIfNull(component);

        if (string.IsNullOrWhiteSpace(component.Id))
        {
            throw new ArgumentException("Component id must not be empty.", nameof(component));
        }

        if (!_components.TryAdd(component.Id, component))
        {
            throw new InvalidOperationException($"Component '{component.Id}' is already registered.");
        }
    }

    public bool TryGet(string componentId, out IComponentDescriptor? component)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(componentId);
        if (_components.TryGetValue(componentId, out IComponentDescriptor? found))
        {
            component = found;
            return true;
        }

        component = null;
        return false;
    }

    public IComponentDescriptor GetRequired(string componentId)
    {
        if (!TryGet(componentId, out IComponentDescriptor? component) || component is null)
        {
            throw new KeyNotFoundException($"Component '{componentId}' is not registered.");
        }

        return component;
    }

    public IReadOnlyCollection<IComponentDescriptor> GetAll() =>
        _components.Values.OrderBy(component => component.Id, StringComparer.Ordinal).ToArray();
}
