using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using UMBFY.Umbraco.ContentStudio.Discovery.Models;
using UMBFY.Umbraco.ContentStudio.Persistence;

namespace UMBFY.Umbraco.ContentStudio.Generation;

public sealed class GenerationValidationResult
{
    public required bool Accepted { get; init; }
    public string? FailureReason { get; init; }
    public IReadOnlyDictionary<string, string>? Values { get; init; }
}

/// <summary>
/// Authoritative whole-output validator. Provider schema claims are ignored; any violation rejects the entire result.
/// </summary>
public static class GenerationOutputValidator
{
    private static readonly JsonDocumentOptions JsonOptions = new()
    {
        AllowTrailingCommas = false,
        CommentHandling = JsonCommentHandling.Disallow,
    };

    public static GenerationValidationResult Validate(GenerationPlan plan, string? outputJson) =>
        Validate(plan, outputJson, businessAware: false, allowedEvidenceItemIds: null);

    public static GenerationValidationResult Validate(
        GenerationPlan plan,
        string? outputJson,
        bool businessAware,
        IReadOnlySet<Guid>? allowedEvidenceItemIds)
    {
        ArgumentNullException.ThrowIfNull(plan);

        if (string.IsNullOrWhiteSpace(outputJson))
            return Fail("Provider returned empty structured output.");

        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(outputJson, JsonOptions);
        }
        catch (JsonException)
        {
            return Fail("Provider output was not valid JSON.");
        }

        using (document)
        {
            if (document.RootElement.ValueKind != JsonValueKind.Object)
                return Fail("Provider output root must be a JSON object.");

            var values = new Dictionary<string, string>(StringComparer.Ordinal);
            HashSet<string> seen = new(StringComparer.Ordinal);

            foreach (JsonProperty property in document.RootElement.EnumerateObject())
            {
                if (string.Equals(property.Name, "evidenceItemIds", StringComparison.Ordinal))
                {
                    if (!businessAware)
                        return Fail("Provider output contained unexpected field 'evidenceItemIds'.");
                    if (property.Value.ValueKind != JsonValueKind.Array)
                        return Fail("evidenceItemIds must be an array.");
                    foreach (JsonElement entry in property.Value.EnumerateArray())
                    {
                        if (entry.ValueKind != JsonValueKind.String
                            || !Guid.TryParse(entry.GetString(), out Guid id)
                            || id == Guid.Empty)
                        {
                            return Fail("evidenceItemIds must contain UUID strings.");
                        }

                        if (allowedEvidenceItemIds is not null && !allowedEvidenceItemIds.Contains(id))
                            return Fail("evidenceItemIds cited knowledge that was not transmitted.");
                    }

                    continue;
                }

                if (!plan.Items.Any(i => string.Equals(i.Role, property.Name, StringComparison.Ordinal)))
                    return Fail($"Provider output contained unexpected field '{property.Name}'.");

                if (property.Value.ValueKind != JsonValueKind.String)
                    return Fail($"Provider output field '{property.Name}' must be a string.");

                seen.Add(property.Name);
                values[property.Name] = property.Value.GetString() ?? string.Empty;
            }

            foreach (GenerationPlanItem item in plan.Items)
            {
                if (!seen.Contains(item.Role))
                    return Fail($"Provider output missing required field '{item.Role}'.");

                string value = values[item.Role];
                GenerationValidationResult field = ValidateField(item, value);
                if (!field.Accepted)
                    return field;

                if (field.Values is not null && field.Values.TryGetValue(item.Role, out string? normalized))
                    values[item.Role] = normalized;
            }

            return new GenerationValidationResult { Accepted = true, Values = values };
        }
    }

    private static GenerationValidationResult ValidateField(GenerationPlanItem item, string value)
    {
        int max = Math.Clamp(item.MaxChars ?? 2000, 1, ContentStudioPersistenceConstants.MaxProposedValueLength);
        if (value.Length > max)
            return Fail($"Field '{item.Role}' exceeds max length {max}.");

        if (item.Mandatory && string.IsNullOrWhiteSpace(value))
            return Fail($"Field '{item.Role}' is mandatory.");

        if (!string.IsNullOrWhiteSpace(item.ValidationRegExp))
        {
            try
            {
                if (!Regex.IsMatch(value, item.ValidationRegExp, RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(250)))
                    return Fail($"Field '{item.Role}' failed property validation pattern.");
            }
            catch (RegexMatchTimeoutException)
            {
                return Fail($"Field '{item.Role}' validation pattern timed out.");
            }
            catch (ArgumentException)
            {
                return Fail($"Field '{item.Role}' has an invalid validation pattern.");
            }
        }

        if (RichTextSubsetSanitizer.RequiresRichTextSanitization(item.EditorKind))
        {
            RichTextSubsetSanitizer.SanitizeResult sanitized = RichTextSubsetSanitizer.Sanitize(value);
            if (!sanitized.Accepted)
                return Fail($"Field '{item.Role}': {sanitized.FailureReason}");
            return new GenerationValidationResult
            {
                Accepted = true,
                Values = new Dictionary<string, string> { [item.Role] = sanitized.NormalizedHtml ?? string.Empty },
            };
        }

        // Plain text: reject raw HTML payloads that look like markup injection.
        if (item.EditorKind is PropertyEditorKind.ShortText or PropertyEditorKind.LongText
            && value.Contains('<') && value.Contains('>'))
        {
            return Fail($"Field '{item.Role}' must not contain HTML markup.");
        }

        return new GenerationValidationResult
        {
            Accepted = true,
            Values = new Dictionary<string, string> { [item.Role] = value },
        };
    }

    public static string HashValue(string? value)
    {
        byte[] bytes = SHA256.HashData(Encoding.UTF8.GetBytes(value ?? string.Empty));
        return Convert.ToHexString(bytes);
    }

    private static GenerationValidationResult Fail(string reason) =>
        new() { Accepted = false, FailureReason = reason };
}
