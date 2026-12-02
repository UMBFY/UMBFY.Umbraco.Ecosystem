using System.Collections.Immutable;
using System.Reflection;
using Umbraco.Cms.Core.Models;

namespace UMBFY.Umbraco.ContentStudio.Inventory;

/// <summary>
/// Dual-channel published-state reader. Umbraco 17 keeps <c>Published</c> on <see cref="IContent"/>;
/// Umbraco 18 moved it. Binding via the runtime type graph avoids a MemberRef mismatch (same approach as Content Guard).
/// </summary>
public sealed class ContentPublicationState
{
    private static readonly Func<IContent, bool>? PublishedGetter = BindBoolGetter("Published");

    public bool ApiBound => PublishedGetter is not null;

    public bool IsPublished(IContent content)
    {
        ArgumentNullException.ThrowIfNull(content);
        return PublishedGetter?.Invoke(content) ?? false;
    }

    public IReadOnlySet<string> GetAvailableCultures(IContent content)
    {
        ArgumentNullException.ThrowIfNull(content);
        IContentBase contentBase = content;
        return contentBase.AvailableCultures is null
            ? ImmutableHashSet<string>.Empty
            : contentBase.AvailableCultures
                .Where(c => !string.IsNullOrWhiteSpace(c))
                .ToImmutableHashSet(StringComparer.OrdinalIgnoreCase);
    }

    private static Func<IContent, bool>? BindBoolGetter(string propertyName)
    {
        PropertyInfo? property = FindInstanceProperty(typeof(IContent), propertyName);
        if (property?.GetMethod is null)
        {
            return null;
        }

        return (Func<IContent, bool>)Delegate.CreateDelegate(typeof(Func<IContent, bool>), property.GetMethod);
    }

    private static PropertyInfo? FindInstanceProperty(Type seed, string propertyName)
    {
        var seen = new HashSet<Type>();
        var queue = new Queue<Type>();
        queue.Enqueue(seed);
        while (queue.Count > 0)
        {
            Type current = queue.Dequeue();
            if (!seen.Add(current))
            {
                continue;
            }

            PropertyInfo? property = current.GetProperty(
                propertyName,
                BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly);
            if (property?.GetMethod is not null)
            {
                return property;
            }

            if (current.BaseType is not null)
            {
                queue.Enqueue(current.BaseType);
            }

            foreach (Type iface in current.GetInterfaces())
            {
                queue.Enqueue(iface);
            }
        }

        return null;
    }
}
