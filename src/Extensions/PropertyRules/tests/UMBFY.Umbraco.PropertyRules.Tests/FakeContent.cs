using System.Reflection;
using Umbraco.Cms.Core.Models;

namespace UMBFY.Umbraco.PropertyRules.Tests;

/// <summary>
/// A minimal <see cref="IContent"/> for validator tests.
/// <para>
/// Built with <see cref="DispatchProxy"/> rather than by implementing the interface:
/// <c>IContent</c> carries a few dozen members, the validator touches five of them, and a
/// hand-written implementation would need editing every time Umbraco adds one. The same
/// pattern is used in the Content Guard suite. Members the validator does not touch return
/// their default, so a test that starts depending on one fails visibly rather than reading
/// a plausible-looking zero.
/// </para>
/// </summary>
internal class FakeContent : DispatchProxy
{
    private Guid _key;
    private string? _name;
    private ISimpleContentType _contentType = null!;
    private IReadOnlyDictionary<(string Alias, string? Culture), object?> _values =
        new Dictionary<(string, string?), object?>();
    private string[] _availableCultures = [];
    private string[] _publishedCultures = [];

    /// <summary>
    /// Creates a fake document.
    /// </summary>
    /// <param name="contentTypeKey">Key of the content type the validator looks rules up by.</param>
    /// <param name="values">
    /// Property values, keyed by alias and culture. Pass a null culture for an invariant
    /// value. The lookup is exact, with no fallback, because Umbraco's own is: an invariant
    /// property's value lives under no culture and <c>GetValue(alias, "en-US")</c> returns
    /// null for it. A fake that fell back hid exactly that, and a variant document's blocks
    /// went unvalidated on a real host while the tests passed.
    /// </param>
    /// <param name="varies">Whether the content type varies by culture.</param>
    /// <param name="availableCultures">Cultures the document has.</param>
    /// <param name="publishedCultures">Cultures this publish is making live.</param>
    /// <param name="name">Document name, used in violation messages.</param>
    internal static IContent Create(
        Guid contentTypeKey,
        IReadOnlyDictionary<(string Alias, string? Culture), object?> values,
        bool varies = false,
        string[]? availableCultures = null,
        string[]? publishedCultures = null,
        string name = "Test document")
    {
        IContent proxy = DispatchProxy.Create<IContent, FakeContent>();
        var fake = (FakeContent)(object)proxy;

        fake._key = Guid.NewGuid();
        fake._name = name;
        fake._values = values;
        fake._availableCultures = availableCultures ?? [];
        fake._publishedCultures = publishedCultures ?? [];
        fake._contentType = FakeSimpleContentType.Create(
            contentTypeKey,
            varies ? ContentVariation.Culture : ContentVariation.Nothing);

        return proxy;
    }

    /// <inheritdoc />
    protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
    {
        switch (targetMethod?.Name)
        {
            case "get_Key":
                return _key;
            case "get_Name":
                return _name;
            case "get_ContentType":
                return _contentType;
            case "get_AvailableCultures":
                return _availableCultures;
            case "get_PublishedCultures":
                return _publishedCultures;
            case "GetValue":
            {
                string alias = (string)args![0]!;
                string? culture = args.Length > 1 ? args[1] as string : null;

                return _values.TryGetValue((alias, culture), out object? value) ? value : null;
            }
        }

        Type? returnType = targetMethod?.ReturnType;
        if (returnType is null || returnType == typeof(void))
        {
            return null;
        }

        return returnType.IsValueType ? Activator.CreateInstance(returnType) : null;
    }
}

/// <summary>The slice of <see cref="ISimpleContentType"/> the validator reads.</summary>
internal class FakeSimpleContentType : DispatchProxy
{
    private Guid _key;
    private ContentVariation _variations;

    internal static ISimpleContentType Create(Guid key, ContentVariation variations)
    {
        ISimpleContentType proxy = DispatchProxy.Create<ISimpleContentType, FakeSimpleContentType>();
        var fake = (FakeSimpleContentType)(object)proxy;
        fake._key = key;
        fake._variations = variations;
        return proxy;
    }

    /// <inheritdoc />
    protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
    {
        switch (targetMethod?.Name)
        {
            case "get_Key":
                return _key;
            case "get_Variations":
                return _variations;
        }

        Type? returnType = targetMethod?.ReturnType;
        if (returnType is null || returnType == typeof(void))
        {
            return null;
        }

        return returnType.IsValueType ? Activator.CreateInstance(returnType) : null;
    }
}
