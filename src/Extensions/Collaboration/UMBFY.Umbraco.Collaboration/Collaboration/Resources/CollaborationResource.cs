using UMBFY.Umbraco.Collaboration.Domain;

namespace UMBFY.Umbraco.Collaboration.Resources;

public sealed record CollaborationResource(CollaborationResourceType Type, string Identifier)
{
    public string Key => $"{Type.ToKey()}:{Identifier}";

    public static CollaborationResource Parse(string key)
    {
        Ensure.NotEmpty(key, nameof(key));

        string[] parts = key.Split(':', 2, StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length != 2)
        {
            throw new FormatException($"Resource key must use '<type>:<identifier>' format. Received '{key}'.");
        }

        if (!Enum.TryParse(parts[0], ignoreCase: true, out CollaborationResourceType type))
        {
            throw new FormatException($"Unknown collaboration resource type '{parts[0]}'.");
        }

        return new CollaborationResource(type, parts[1]);
    }
}

internal static class CollaborationResourceTypeExtensions
{
    internal static string ToKey(this CollaborationResourceType type) =>
        type switch
        {
            CollaborationResourceType.Content => "content",
            CollaborationResourceType.Media => "media",
            CollaborationResourceType.Element => "element",
            CollaborationResourceType.Dictionary => "dictionary",
            CollaborationResourceType.Forms => "forms",
            CollaborationResourceType.Workflow => "workflow",
            CollaborationResourceType.Custom => "custom",
            _ => throw new ArgumentOutOfRangeException(nameof(type), type, "Unsupported collaboration resource type."),
        };
}
