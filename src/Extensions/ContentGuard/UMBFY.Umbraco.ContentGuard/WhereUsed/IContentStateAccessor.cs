using System.Collections.Immutable;
using System.Reflection;
using Umbraco.Cms.Core.Models;

namespace UMBFY.Umbraco.ContentGuard.WhereUsed;

/// <summary>
/// Abstraction over Umbraco content publish/culture state so shared code never binds directly to
/// version-sensitive members such as <c>IContent.Published</c> / <c>IContent.PublishedCultures</c>.
/// </summary>
public interface IContentStateAccessor
{
    bool IsPublished(IContent content);

    IReadOnlySet<string> GetAvailableCultures(IContent content);

    IReadOnlySet<string> GetPublishedCultures(IContent content);

    bool IsCulturePublished(IContent content, string culture);

    /// <summary>
    /// True when the invariant published-state API was successfully bound against the loaded Umbraco runtime.
    /// </summary>
    bool PublishedApiBound { get; }

    /// <summary>
    /// True when published-culture APIs were successfully bound against the loaded Umbraco runtime.
    /// </summary>
    bool PublishedCulturesApiBound { get; }
}

/// <summary>
/// Runtime-bound content-state accessor that works against both Umbraco 17 and 18 from a single binary.
/// <para>
/// U17 declares <c>Published</c> / <c>PublishedCultures</c> / <c>IsCulturePublished</c> on <see cref="IContent"/>.
/// U18 moved them to <c>IPublishableContentBase</c>. A compile-time call to either declaring type embeds
/// an incompatible MemberRef for the other major. This accessor discovers the members via the runtime
/// interface graph and caches delegates — no <see cref="MissingMethodException"/> swallowing and no
/// compile-time binding to the moved APIs.
/// </para>
/// <para>
/// <c>AvailableCultures</c> remains on <see cref="IContentBase"/> on both majors and is called directly.
/// <c>Trashed</c> remains on <c>ITreeEntity</c> and is called directly by callers.
/// </para>
/// </summary>
public sealed class UmbracoContentStateAccessor : IContentStateAccessor
{
    private static readonly Func<IContent, bool>? PublishedGetter = BindBoolGetter("Published");

    private static readonly Func<IContent, IEnumerable<string>?> PublishedCulturesGetter =
        BindEnumerableGetter("PublishedCultures");

    private static readonly Func<IContent, string, bool>? IsCulturePublishedInvoker =
        BindIsCulturePublished();

    public bool PublishedApiBound => PublishedGetter is not null;

    public bool PublishedCulturesApiBound => PublishedCulturesGetter is not null
        && !ReferenceEquals(PublishedCulturesGetter, UnboundEnumerableGetter);

    public bool IsPublished(IContent content)
    {
        ArgumentNullException.ThrowIfNull(content);
        if (PublishedGetter is null)
        {
            throw new InvalidOperationException(
                "Content Guard could not bind Published against the loaded Umbraco.Cms.Core runtime. " +
                "Supported hosts are Umbraco 17 and 18.");
        }

        return PublishedGetter(content);
    }

    public IReadOnlySet<string> GetAvailableCultures(IContent content)
    {
        ArgumentNullException.ThrowIfNull(content);
        IContentBase contentBase = content;
        return ToSet(contentBase.AvailableCultures);
    }

    public IReadOnlySet<string> GetPublishedCultures(IContent content)
    {
        ArgumentNullException.ThrowIfNull(content);
        if (!PublishedCulturesApiBound)
        {
            throw new InvalidOperationException(
                "Content Guard could not bind PublishedCultures against the loaded Umbraco.Cms.Core runtime. " +
                "Supported hosts are Umbraco 17 and 18.");
        }

        return ToSet(PublishedCulturesGetter(content));
    }

    public bool IsCulturePublished(IContent content, string culture)
    {
        ArgumentNullException.ThrowIfNull(content);
        if (string.IsNullOrWhiteSpace(culture))
            return false;

        if (IsCulturePublishedInvoker is not null)
            return IsCulturePublishedInvoker(content, culture);

        // Fallback: membership in published cultures when the method moved but property binds.
        return GetPublishedCultures(content).Contains(culture);
    }

    private static IReadOnlySet<string> ToSet(IEnumerable<string>? cultures) =>
        cultures is null
            ? ImmutableHashSet<string>.Empty
            : cultures
                .Where(c => !string.IsNullOrWhiteSpace(c))
                .ToImmutableHashSet(StringComparer.OrdinalIgnoreCase);

    private static readonly Func<IContent, IEnumerable<string>?> UnboundEnumerableGetter = static _ => null;

    private static Func<IContent, bool>? BindBoolGetter(string propertyName)
    {
        var property = FindInstanceProperty(typeof(IContent), propertyName);
        if (property?.GetMethod is null)
            return null;

        return content => (bool)property.GetValue(content)!;
    }

    private static Func<IContent, IEnumerable<string>?> BindEnumerableGetter(string propertyName)
    {
        var property = FindInstanceProperty(typeof(IContent), propertyName);
        if (property?.GetMethod is null)
            return UnboundEnumerableGetter;

        return content => property.GetValue(content) as IEnumerable<string>;
    }

    private static Func<IContent, string, bool>? BindIsCulturePublished()
    {
        var method = FindInstanceMethod(typeof(IContent), "IsCulturePublished", [typeof(string)]);
        if (method is null)
            return null;

        return (content, culture) => (bool)method.Invoke(content, [culture])!;
    }

    private static PropertyInfo? FindInstanceProperty(Type root, string name)
    {
        foreach (var type in EnumerateTypeGraph(root))
        {
            var property = type.GetProperty(
                name,
                BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly);
            if (property?.GetMethod is not null)
                return property;
        }

        return root.GetProperty(name, BindingFlags.Public | BindingFlags.Instance);
    }

    private static MethodInfo? FindInstanceMethod(Type root, string name, Type[] parameters)
    {
        foreach (var type in EnumerateTypeGraph(root))
        {
            var method = type.GetMethod(
                name,
                BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly,
                binder: null,
                types: parameters,
                modifiers: null);
            if (method is not null)
                return method;
        }

        return root.GetMethod(name, BindingFlags.Public | BindingFlags.Instance, binder: null, types: parameters, modifiers: null);
    }

    private static IEnumerable<Type> EnumerateTypeGraph(Type root)
    {
        yield return root;
        foreach (var iface in root.GetInterfaces())
            yield return iface;
    }
}

/// <summary>
/// Test double that returns configured publish/culture state without touching Umbraco APIs.
/// </summary>
public sealed class FixedContentStateAccessor : IContentStateAccessor
{
    private readonly bool _published;
    private readonly IReadOnlySet<string> _available;
    private readonly IReadOnlySet<string> _publishedCultures;

    public FixedContentStateAccessor(
        bool published = true,
        IEnumerable<string>? available = null,
        IEnumerable<string>? publishedCultures = null)
    {
        _published = published;
        _available = available?.ToImmutableHashSet(StringComparer.OrdinalIgnoreCase)
            ?? ImmutableHashSet<string>.Empty;
        _publishedCultures = publishedCultures?.ToImmutableHashSet(StringComparer.OrdinalIgnoreCase)
            ?? ImmutableHashSet<string>.Empty;
    }

    public bool PublishedApiBound => true;

    public bool PublishedCulturesApiBound => true;

    public bool IsPublished(IContent content) => _published;

    public IReadOnlySet<string> GetAvailableCultures(IContent content) => _available;

    public IReadOnlySet<string> GetPublishedCultures(IContent content) => _publishedCultures;

    public bool IsCulturePublished(IContent content, string culture) =>
        !string.IsNullOrWhiteSpace(culture)
        && _publishedCultures.Contains(culture);
}
