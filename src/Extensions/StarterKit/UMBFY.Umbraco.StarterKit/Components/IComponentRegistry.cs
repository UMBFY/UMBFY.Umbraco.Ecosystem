namespace UMBFY.Umbraco.StarterKit.Components;

/// <summary>
/// Deterministic component registration and lookup.
/// </summary>
public interface IComponentRegistry
{
    void Register(IComponentDescriptor component);

    bool TryGet(string componentId, out IComponentDescriptor? component);

    IComponentDescriptor GetRequired(string componentId);

    IReadOnlyCollection<IComponentDescriptor> GetAll();
}
