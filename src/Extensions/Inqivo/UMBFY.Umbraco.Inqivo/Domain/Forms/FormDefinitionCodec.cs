using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace UMBFY.Umbraco.Inqivo.Domain.Forms;

/// <summary>Bounded, version-specific internal persisted representation. Unknown versions must not be rewritten.</summary>
internal static class FormDefinitionCodec
{
    public const int CurrentSchemaVersion = 1;
    public const int MaxUtf8Bytes = 256 * 1024;
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        MaxDepth = 16,
        RespectNullableAnnotations = true,
        RespectRequiredConstructorParameters = true,
        Converters = { new JsonStringEnumConverter<FormFieldKind>(JsonNamingPolicy.CamelCase, allowIntegerValues: false) },
    };

    public static bool TryWrite(FormDefinition definition, out string json)
    {
        json = string.Empty;
        if (FormDefinitionValidator.Validate("Definition", definition).Count != 0)
            return false;

        string serialized = JsonSerializer.Serialize(definition, Options);
        if (Encoding.UTF8.GetByteCount(serialized) > MaxUtf8Bytes)
            return false;

        json = serialized;
        return true;
    }

    public static bool TryRead(int schemaVersion, string? json, out FormDefinition? definition)
    {
        definition = null;
        if (schemaVersion != CurrentSchemaVersion || string.IsNullOrEmpty(json)
            || json.Length > MaxUtf8Bytes || Encoding.UTF8.GetByteCount(json) > MaxUtf8Bytes)
            return false;

        try
        {
            FormDefinition? parsed = JsonSerializer.Deserialize<FormDefinition>(json, Options);
            if (parsed is null || FormDefinitionValidator.Validate("Definition", parsed).Count != 0)
                return false;

            definition = parsed;
            return true;
        }
        catch (JsonException)
        {
            return false;
        }
    }
}
