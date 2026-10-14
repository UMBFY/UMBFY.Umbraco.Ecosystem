using System.Reflection;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Published;
using Umbraco.Cms.Core.Models.PublishedContent;

namespace UMBFY.Umbraco.StarterKit.Tests;

/// <summary>
/// Minimal published-content fakes built on <see cref="DispatchProxy"/> so Site Builder mappers can be
/// tested without a running Umbraco instance (works for both the 17 and 18 interface shapes).
/// </summary>
internal static class Fake
{
    public static IPublishedElement Element(string alias, params (string Alias, object? Value)[] values) =>
        Element(alias, Guid.NewGuid(), values);

    /// <summary>A published document (Home, Site Settings, …) with the given property values.</summary>
    public static IPublishedContent Content(string alias, Guid key, params (string Alias, object? Value)[] values) =>
        Build<IPublishedContent>(alias, key, values);

    public static IPublishedElement Element(string alias, Guid key, params (string Alias, object? Value)[] values) =>
        Build<IPublishedElement>(alias, key, values);

    private static T Build<T>(string alias, Guid key, (string Alias, object? Value)[] values)
        where T : class, IPublishedElement
    {
        Dictionary<string, object?> map = values.ToDictionary(v => v.Alias, v => v.Value, StringComparer.OrdinalIgnoreCase);
        IPublishedContentType contentType = Proxy<IPublishedContentType>((method, _) => method.Name switch
        {
            "get_Alias" => alias,
            "get_Key" => Guid.Empty,
            _ => Default(method.ReturnType),
        });

        return Proxy<T>((method, args) => method.Name switch
        {
            "get_ContentType" => contentType,
            "get_Key" => key,
            "get_Name" => alias,
            "GetProperty" => map.TryGetValue((string)args![0]!, out object? value) ? Property((string)args[0]!, value) : null,
            "get_Properties" => map.Select(kv => Property(kv.Key, kv.Value)).ToArray(),
            _ => Default(method.ReturnType),
        });
    }

    private static IPublishedProperty Property(string alias, object? value) =>
        Proxy<IPublishedProperty>((method, _) => method.Name switch
        {
            "get_Alias" => alias,
            "HasValue" => value is not null && !(value is string s && s.Length == 0),
            "GetValue" => value,
            "GetSourceValue" => value,
            _ => Default(method.ReturnType),
        });

    private static T Proxy<T>(Func<MethodInfo, object?[]?, object?> handler)
        where T : class
    {
        T proxy = DispatchProxy.Create<T, FakeProxyHandler>();
        ((FakeProxyHandler)(object)proxy).Callback = handler;
        return proxy;
    }

    private static object? Default(Type type) =>
        type == typeof(void) || !type.IsValueType ? null : Activator.CreateInstance(type);
}

/// <summary>DispatchProxy handler (must be public for proxy generation).</summary>
public class FakeProxyHandler : DispatchProxy
{
    public Func<MethodInfo, object?[]?, object?> Callback { get; set; } = (_, _) => null;

    protected override object? Invoke(MethodInfo? targetMethod, object?[]? args) =>
        targetMethod is null ? null : Callback(targetMethod, args);
}

/// <summary>Media resolver fake: values that are already <see cref="UmbfyImage"/> are returned as-is.</summary>
internal sealed class FakeMediaResolver : IUmbfyMediaResolver
{
    public Dictionary<Guid, string> ByKey { get; } = [];

    public UmbfyImage? Image(IPublishedElement? element, string alias, string? altOverride = null) =>
        PublishedValues.Raw(element, alias) is UmbfyImage image
            ? altOverride is null ? image : image with { Alt = altOverride }
            : null;

    public IReadOnlyList<UmbfyImage> Images(IPublishedElement? element, string alias) =>
        PublishedValues.Raw(element, alias) switch
        {
            UmbfyImage single => [single],
            IEnumerable<UmbfyImage> many => many.ToArray(),
            _ => [],
        };

    public string? UrlForKey(Guid mediaKey) => ByKey.TryGetValue(mediaKey, out string? url) ? url : null;
}

/// <summary>In-memory navigation fake: root Home keys and "ancestors of type Home" per node.</summary>
internal static class FakeNavigation
{
    public static global::Umbraco.Cms.Core.Services.Navigation.IDocumentNavigationQueryService Create(Guid[] homes, Dictionary<Guid, Guid[]> ancestors)
    {
        var proxy = DispatchProxy.Create<global::Umbraco.Cms.Core.Services.Navigation.IDocumentNavigationQueryService, FakeProxyHandler>();
        ((FakeProxyHandler)(object)proxy).Callback = (method, args) =>
        {
            switch (method.Name)
            {
                case "TryGetRootKeysOfType":
                    args![1] = homes.AsEnumerable();
                    return true;
                case "TryGetAncestorsKeysOfType":
                    bool known = ancestors.TryGetValue((Guid)args![0]!, out Guid[]? keys);
                    args[2] = (keys ?? []).AsEnumerable();
                    return known;
                default:
                    return method.ReturnType == typeof(bool) ? false : null;
            }
        };
        return proxy;
    }
}
