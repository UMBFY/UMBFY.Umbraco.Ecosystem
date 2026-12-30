using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using UMBFY.Umbraco.Inqivo.Domain.Forms;

namespace UMBFY.Umbraco.Inqivo.Domain.Workflows;

/// <summary>Strict versioned configuration validated against the exact immutable form publication.</summary>
internal static class WorkflowDefinitionCodec
{
    public const int SchemaVersion = 1;
    public const int MaxActions = 20;
    public const int MaxBindings = 20;
    public const int MaxUtf8Bytes = 64 * 1024;

    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        MaxDepth = 8,
        RespectNullableAnnotations = true,
        RespectRequiredConstructorParameters = true,
    };

    public static bool TryWrite(WorkflowDefinition definition, FormDefinition form, WorkflowActionCatalog catalog, out string json)
    {
        json = string.Empty;
        if (!IsValid(definition, form, catalog))
            return false;
        string serialized = JsonSerializer.Serialize(definition, Options);
        if (Encoding.UTF8.GetByteCount(serialized) > MaxUtf8Bytes)
            return false;
        json = serialized;
        return true;
    }

    public static bool TryRead(int schemaVersion, string? json, FormDefinition form, WorkflowActionCatalog catalog, out WorkflowDefinition? definition)
    {
        definition = null;
        if (schemaVersion != SchemaVersion || string.IsNullOrEmpty(json)
            || json.Length > MaxUtf8Bytes || Encoding.UTF8.GetByteCount(json) > MaxUtf8Bytes)
            return false;
        try
        {
            using JsonDocument document = JsonDocument.Parse(json, new JsonDocumentOptions { MaxDepth = 8 });
            if (!HasUniqueProperties(document.RootElement))
                return false;
            WorkflowDefinition? parsed = document.RootElement.Deserialize<WorkflowDefinition>(Options);
            if (!IsValid(parsed, form, catalog))
                return false;
            definition = parsed;
            return true;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    internal static bool IsAlias(string? value) =>
        value is { Length: > 0 and <= 64 } && value[0] is >= 'a' and <= 'z'
        && value.All(c => c is >= 'a' and <= 'z' or >= '0' and <= '9' or '-');

    private static bool IsValid(WorkflowDefinition? definition, FormDefinition form, WorkflowActionCatalog catalog)
    {
        if (definition?.Actions is null || definition.Actions.Count > MaxActions)
            return false;
        var actionIds = new HashSet<Guid>();
        var fields = form.Fields.ToDictionary(field => field.Id);
        foreach (WorkflowAction action in definition.Actions)
        {
            if (action is null || action.Id == Guid.Empty || !actionIds.Add(action.Id)
                || !IsAlias(action.ProviderAlias) || action.Bindings is null || action.Bindings.Count > MaxBindings
                || catalog.Find(action.ProviderAlias) is not { } descriptor)
                return false;
            var names = new HashSet<string>(StringComparer.Ordinal);
            foreach (WorkflowFieldBinding binding in action.Bindings)
            {
                if (binding is null || !IsAlias(binding.Name) || !names.Add(binding.Name)
                    || !fields.TryGetValue(binding.FieldId, out FormField? field)
                    || descriptor.Inputs.FirstOrDefault(input => input.Name == binding.Name) is not { } spec
                    || !spec.AllowedKinds.Contains(field.Kind))
                    return false;
            }
            if (descriptor.Inputs.Any(input => input.Required && !names.Contains(input.Name)))
                return false;
        }
        return true;
    }

    internal static bool HasUniqueProperties(JsonElement element)
    {
        if (element.ValueKind == JsonValueKind.Object)
        {
            var names = new HashSet<string>(StringComparer.Ordinal);
            foreach (JsonProperty property in element.EnumerateObject())
                if (!names.Add(property.Name) || !HasUniqueProperties(property.Value))
                    return false;
        }
        else if (element.ValueKind == JsonValueKind.Array)
        {
            foreach (JsonElement item in element.EnumerateArray())
                if (!HasUniqueProperties(item))
                    return false;
        }
        return true;
    }
}
