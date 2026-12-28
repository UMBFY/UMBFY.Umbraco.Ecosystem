using System.Net;
using System.Text.Json;

namespace UMBFY.Umbraco.StarterKit.SiteBuilder.Forms;

/// <summary>
/// The <see cref="FormTexts"/> of the page being rendered. The markup renderers are static and build strings, so the
/// render entry points (<c>UmbfyBlockRenderer</c> and the <c>Html.Umbfy…</c> helpers) open a scope with the page's
/// texts. Outside a scope the texts are English.
/// </summary>
public static class VisitorTexts
{
    private static readonly AsyncLocal<FormTexts?> Scoped = new();

    /// <summary>The texts the public scripts need, by the name they use for them.</summary>
    private static readonly (string Name, string Key)[] ScriptTexts =
    [
        ("menuOpen", FormTexts.MenuOpen),
        ("menuClose", FormTexts.MenuClose),
        ("backToTop", FormTexts.BackToTop),
        ("close", FormTexts.Close),
        ("imageViewer", FormTexts.ImageViewer),
        ("previousImage", FormTexts.PreviousImage),
        ("nextImage", FormTexts.NextImage),
        ("playVideo", FormTexts.PlayVideo),
        ("pauseVideo", FormTexts.PauseVideo),
        ("muteVideo", FormTexts.MuteVideo),
        ("unmuteVideo", FormTexts.UnmuteVideo),
        ("play", FormTexts.Play),
        ("pause", FormTexts.Pause),
        ("mute", FormTexts.Mute),
        ("unmute", FormTexts.Unmute),
        ("playBackground", FormTexts.PlayBackground),
        ("pauseBackground", FormTexts.PauseBackground),
    ];

    public static FormTexts Current => Scoped.Value ?? FormTexts.Default;

    /// <summary>Uses <paramref name="texts"/> until the result is disposed; scopes nest.</summary>
    public static IDisposable Use(FormTexts texts)
    {
        FormTexts? before = Scoped.Value;
        Scoped.Value = texts;
        return new Scope(before);
    }

    /// <summary>The current text, HTML-encoded, with its placeholders filled in.</summary>
    public static string Html(string key, params object?[] values) =>
        WebUtility.HtmlEncode(values.Length == 0 ? Current[key] : Current.Format(key, values));

    /// <summary>
    /// The website's own texts for the public scripts (<c>#umbfy-texts</c>), or nothing when it uses the English ones,
    /// which the scripts carry themselves.
    /// </summary>
    public static string ScriptData(FormTexts texts)
    {
        Dictionary<string, string> own = new(StringComparer.Ordinal);
        foreach ((string name, string key) in ScriptTexts)
        {
            if (texts.Own(key) is { } text)
            {
                own[name] = text;
            }
        }

        // The default JSON encoder escapes < and >, so a text cannot close the element.
        return own.Count == 0
            ? string.Empty
            : "<script type=\"application/json\" id=\"umbfy-texts\">" + JsonSerializer.Serialize(own) + "</script>\n";
    }

    private sealed class Scope(FormTexts? before) : IDisposable
    {
        public void Dispose() => Scoped.Value = before;
    }
}
