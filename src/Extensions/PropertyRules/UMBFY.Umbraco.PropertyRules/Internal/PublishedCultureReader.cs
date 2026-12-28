using System.Collections.Concurrent;
using System.Reflection;

namespace UMBFY.Umbraco.PropertyRules.Internal;

/// <summary>
/// Reads the cultures a content item is publishing, without naming the interface that
/// declares them.
/// <para>
/// Umbraco 18 moved <c>PublishedCultures</c>, <c>Published</c> and their neighbours off
/// <c>IContent</c> onto a new <c>IPublishableContentBase</c>, which does not exist in
/// Umbraco 17. This package compiles against 17 (ADR-0003), so a direct call compiles to
/// <c>callvirt IContent::get_PublishedCultures</c> and throws
/// <see cref="MissingMethodException"/> on an 18 host. That was observed on a live 18.1.1
/// install, where it disabled publish enforcement altogether because the handler fails
/// open on error.
/// </para>
/// <para>
/// The concrete content class carries the property on both channels, so it is looked up by
/// name on the runtime type and the result cached per type. An Umbraco that does not expose
/// it at all yields nothing, and the caller then validates every available culture: broader
/// than necessary, never narrower.
/// </para>
/// </summary>
internal static class PublishedCultureReader
{
    private const string PropertyName = "PublishedCultures";

    private static readonly ConcurrentDictionary<Type, PropertyInfo?> Properties = new();

    /// <summary>The cultures being published, or empty when the host does not say.</summary>
    internal static IReadOnlyList<string> Read(object content)
    {
        Guard.NotNull(content);

        PropertyInfo? property = Properties.GetOrAdd(
            content.GetType(),
            static type => type.GetProperty(PropertyName, BindingFlags.Public | BindingFlags.Instance));

        if (property is null)
        {
            return Array.Empty<string>();
        }

        return property.GetValue(content) is IEnumerable<string> cultures
            ? cultures.ToArray()
            : Array.Empty<string>();
    }

    /// <summary>Whether this runtime exposes the property at all, for diagnostics.</summary>
    internal static bool IsAvailableOn(object content) =>
        Properties.GetOrAdd(
            Guard.NotNull(content).GetType(),
            static type => type.GetProperty(PropertyName, BindingFlags.Public | BindingFlags.Instance)) is not null;
}
