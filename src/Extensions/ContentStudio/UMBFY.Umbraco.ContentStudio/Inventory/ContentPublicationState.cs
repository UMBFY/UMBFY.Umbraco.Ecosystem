using System.Collections.Immutable;
using System.Reflection;
using Umbraco.Cms.Core.Models;
using Umbraco.Extensions;

namespace UMBFY.Umbraco.ContentStudio.Inventory;

/// <summary>
/// Dual-channel published-state reader. Umbraco 17 keeps <c>Published</c> on <see cref="IContent"/>;
/// Umbraco 18 moved it. Binding via the runtime type graph avoids a MemberRef mismatch (same approach as Content Guard).
/// </summary>
public sealed class ContentPublicationState
{
    private const BindingFlags Declared = BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly;

    private static readonly Func<IContent, bool>? PublishedGetter = BindBoolGetter("Published");

    private static readonly Func<IContent, string, bool>? CulturePublished = BindCultureMethod("IsCulturePublished");

    public bool ApiBound => PublishedGetter is not null;

    public bool IsPublished(IContent content)
    {
        ArgumentNullException.ThrowIfNull(content);
        return PublishedGetter?.Invoke(content) ?? false;
    }

    /// <summary>Whether visitors can open the page in this language. A page without language variants has one state for all.</summary>
    public bool IsPublished(IContent content, string? culture) =>
        IsPublished(content)
        && (string.IsNullOrWhiteSpace(culture)
            || !content.ContentType.VariesByCulture()
            || CulturePublished?.Invoke(content, culture) == true);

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
        PropertyInfo? property = FindInstanceMember(typeof(IContent), t => t.GetProperty(propertyName, Declared));
        if (property?.GetMethod is null)
        {
            return null;
        }

        return (Func<IContent, bool>)Delegate.CreateDelegate(typeof(Func<IContent, bool>), property.GetMethod);
    }

    private static Func<IContent, string, bool>? BindCultureMethod(string methodName) =>
        FindInstanceMember(typeof(IContent), t => t.GetMethod(methodName, Declared, [typeof(string)])) is { } method
            ? method.CreateDelegate<Func<IContent, string, bool>>()
            : null;

    private static T? FindInstanceMember<T>(Type seed, Func<Type, T?> find)
        where T : MemberInfo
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

            if (find(current) is { } member)
            {
                return member;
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
