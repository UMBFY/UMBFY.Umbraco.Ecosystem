namespace UMBFY.Umbraco.ContentStudio.Discovery.Models;

/// <summary>Stable capability classification for a property editor. Values are JSON-serialized as camelCase strings.</summary>
public static class PropertyEditorKind
{
    public const string ShortText = "shortText";
    public const string LongText = "longText";
    public const string RichText = "richText";
    public const string Numeric = "numeric";
    public const string Boolean = "boolean";
    public const string DateTime = "dateTime";
    public const string Dropdown = "dropdown";
    public const string CheckboxList = "checkboxList";
    public const string ContentPicker = "contentPicker";
    public const string MediaPicker = "mediaPicker";
    public const string MultiUrlPicker = "multiUrlPicker";
    public const string BlockGrid = "blockGrid";
    public const string BlockList = "blockList";
    public const string Unsupported = "unsupported";
    public const string Unknown = "unknown";
}
