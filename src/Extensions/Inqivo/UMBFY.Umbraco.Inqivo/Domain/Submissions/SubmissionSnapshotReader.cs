using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using UMBFY.Umbraco.Inqivo.Domain.Forms;

namespace UMBFY.Umbraco.Inqivo.Domain.Submissions;

internal static class SubmissionSnapshotReader
{
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        MaxDepth = 8,
        RespectNullableAnnotations = true,
        RespectRequiredConstructorParameters = true,
    };

    // Revalidate the exact canonical representation and consent evidence; never expose unsupported/corrupt data.
    internal static bool TryRead(FormDefinition definition, int schemaVersion, string? json,
        IReadOnlyList<ConsentEvidence> evidence, out IReadOnlyList<SubmissionFieldInput> fields)
    {
        fields = [];
        if (schemaVersion != SubmissionValueValidator.SchemaVersion || string.IsNullOrEmpty(json)
            || json.Length > SubmissionValueValidator.MaxBytes || Encoding.UTF8.GetByteCount(json) > SubmissionValueValidator.MaxBytes)
            return false;
        try
        {
            var parsed = JsonSerializer.Deserialize<SubmissionFieldInput[]>(json, Options);
            var result = SubmissionValueValidator.Normalize(definition, parsed);
            if (result.Value is not { } normalized || parsed is null
                || !string.Equals(normalized.ValuesJson, json, StringComparison.Ordinal)
                || evidence.Count != normalized.Consents.Count
                || !evidence.OrderBy(item => item.FieldId).SequenceEqual(normalized.Consents.OrderBy(item => item.FieldId)))
                return false;
            fields = parsed;
            return true;
        }
        catch (JsonException)
        {
            return false;
        }
    }
}
