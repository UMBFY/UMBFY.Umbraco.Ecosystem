using System.Globalization;
using System.Net.Mail;
using System.Text;
using System.Text.Json;
using UMBFY.Umbraco.Inqivo.Domain.Forms;

namespace UMBFY.Umbraco.Inqivo.Domain.Submissions;

internal sealed record SubmissionFieldInput(Guid FieldId, IReadOnlyList<string>? Values);
internal sealed record SubmissionIssue(Guid? FieldId, string Code);
internal sealed record SubmissionValue(Guid FieldId, IReadOnlyList<string> Values);
internal sealed record ConsentEvidence(Guid FieldId, bool Granted, string Label, string HelpText);
internal sealed record NormalizedSubmission(string ValuesJson, IReadOnlyList<ConsentEvidence> Consents)
{
    // Avoid putting normalized visitor values in incidental diagnostic formatting.
    public override string ToString() => nameof(NormalizedSubmission);
}
internal sealed record SubmissionValidation(NormalizedSubmission? Value, IReadOnlyList<SubmissionIssue> Issues);

/// <summary>Validates submitted values against a server-loaded immutable definition, never the current draft.
/// The internal normalized format is intentionally not a public wire contract.</summary>
internal static class SubmissionValueValidator
{
    internal const int SchemaVersion = 1;
    internal const int MaxShortText = 500;
    internal const int MaxLongText = 5000;
    internal const int MaxEmail = 254;
    internal const int MaxTelephone = 64;
    internal const int MaxBytes = 128 * 1024;
    private static readonly UTF8Encoding Utf8 = new(false, true);
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        MaxDepth = 8,
    };

    // Cheap, bounded checks before taking a database write lock. An empty list is allowed for optional fields.
    internal static SubmissionIssue? CheckShape(IReadOnlyList<SubmissionFieldInput>? fields)
    {
        if (fields is null)
            return new(null, "required");
        if (fields.Count > FormDefinitionValidator.MaxFields)
            return new(null, "tooManyFields");

        var ids = new HashSet<Guid>();
        int bytes = 0;
        foreach (SubmissionFieldInput? field in fields)
        {
            if (field is null || field.FieldId == Guid.Empty || !ids.Add(field.FieldId))
                return new(null, "invalidOrDuplicateField");
            if (field.Values is null)
                return new(field.FieldId, "required");
            if (field.Values.Count > FormDefinitionValidator.MaxOptions)
                return new(field.FieldId, "tooManyValues");
            foreach (string? value in field.Values)
            {
                if (value is null)
                    return new(field.FieldId, "invalidValue");
                if (value.Length > MaxLongText)
                    return new(field.FieldId, "tooLong");
                try
                {
                    bytes += Utf8.GetByteCount(value);
                }
                catch (EncoderFallbackException)
                {
                    return new(field.FieldId, "invalidText");
                }
                if (bytes > MaxBytes)
                    return new(null, "tooLarge");
            }
        }
        return null;
    }

    internal static SubmissionValidation Normalize(FormDefinition definition, IReadOnlyList<SubmissionFieldInput>? fields)
    {
        if (CheckShape(fields) is { } shape)
            return new(null, [shape]);
        if (FormDefinitionValidator.Validate("Published form", definition, publishing: true).Count != 0)
            return new(null, [new(null, "invalidDefinition")]);

        var issues = new List<SubmissionIssue>();
        var known = definition.Fields.Select(f => f.Id).ToHashSet();
        var inputs = fields!.ToDictionary(f => f.FieldId, f => f.Values!);
        foreach (Guid id in inputs.Keys)
            if (!known.Contains(id))
                issues.Add(new(id, "unknownField"));

        var values = new List<SubmissionValue>();
        var consents = new List<ConsentEvidence>();
        foreach (FormField field in definition.Fields)
        {
            IReadOnlyList<string> supplied = inputs.TryGetValue(field.Id, out IReadOnlyList<string>? input) && input is not null ? input : [];
            string? error = NormalizeField(field, supplied, out string[] normalized);
            if (error is not null)
            {
                issues.Add(new(field.Id, error));
                continue;
            }

            // Canonical ordering is the publication's field and option order, not the request's order.
            if (normalized.Length != 0)
                values.Add(new(field.Id, normalized));

            if (field.Kind == FormFieldKind.Consent)
                consents.Add(new(field.Id, normalized[0] == "true", field.Label, field.HelpText));
        }

        if (issues.Count != 0)
            return new(null, issues);

        string json = JsonSerializer.Serialize(values, JsonOptions);
        if (Utf8.GetByteCount(json) > MaxBytes)
            return new(null, [new(null, "tooLarge")]);

        return new(new(json, consents), []);
    }

    private static string? NormalizeField(FormField field, IReadOnlyList<string> input, out string[] values)
    {
        values = [];
        if (field.Kind is FormFieldKind.Checkbox or FormFieldKind.Consent)
        {
            // Absence is never affirmative consent; false means no grant, not an explicit opt-out event.
            if (input.Count > 1)
                return "invalidCardinality";
            string value = input.Count == 0 ? "false" : input[0];
            if (value is not ("true" or "false"))
                return "invalidBoolean";
            if (field.Required && value != "true")
                return "required";
            values = [value];
            return null;
        }

        if (field.Kind is FormFieldKind.Select or FormFieldKind.Radio or FormFieldKind.Checkboxes)
        {
            if (field.Kind != FormFieldKind.Checkboxes && input.Count > 1)
                return "invalidCardinality";
            if (input.Count == 0 || (field.Kind != FormFieldKind.Checkboxes && input.Count == 1 && input[0].Length == 0))
                return field.Required ? "required" : null;

            var allowed = field.Options.Select(option => option.Id).ToHashSet();
            var selected = new HashSet<Guid>();
            foreach (string raw in input)
            {
                if (raw.Length != 36 || !Guid.TryParseExact(raw, "D", out Guid id) || !allowed.Contains(id) || !selected.Add(id))
                    return "invalidOption";
            }
            values = field.Options.Where(option => selected.Contains(option.Id)).Select(option => option.Id.ToString("D")).ToArray();
            return null;
        }

        if (input.Count > 1)
            return "invalidCardinality";
        if (input.Count == 0)
            return field.Required ? "required" : null;

        string rawValue = input[0];
        bool multiline = field.Kind == FormFieldKind.LongText;
        if (rawValue.Any(ch => char.IsControl(ch) && (!multiline || ch is not ('\r' or '\n' or '\t'))))
            return "invalidText";
        string text = rawValue.Trim();
        if (text.Length == 0)
            return field.Required ? "required" : null;

        switch (field.Kind)
        {
            case FormFieldKind.ShortText:
                if (text.Length > MaxShortText)
                    return "tooLong";
                break;
            case FormFieldKind.LongText:
                text = text.Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n');
                break;
            case FormFieldKind.Email:
                if (text.Length > MaxEmail)
                    return "tooLong";
                if (text.Any(char.IsWhiteSpace) || !MailAddress.TryCreate(text, out MailAddress? address)
                    || address is null || !string.Equals(address.Address, text, StringComparison.Ordinal))
                    return "invalidEmail";
                break;
            case FormFieldKind.Telephone:
                if (text.Length > MaxTelephone)
                    return "tooLong";
                if (!text.Any(char.IsAsciiDigit)
                    || text.Any(ch => !char.IsAsciiDigit(ch) && ch is not ('+' or ' ' or '(' or ')' or '-' or '.'))
                    || text.LastIndexOf('+') > 0)
                    return "invalidTelephone";
                break;
            case FormFieldKind.Number:
                // No locale ambiguity, exponents, thousands separators or precision-losing rounding.
                if (text.Count(char.IsAsciiDigit) > 28
                    || text.Any(ch => !char.IsAsciiDigit(ch) && ch is not ('+' or '-' or '.'))
                    || !decimal.TryParse(text, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint,
                        CultureInfo.InvariantCulture, out decimal number))
                    return "invalidNumber";
                text = number.ToString("0.############################", CultureInfo.InvariantCulture);
                break;
            case FormFieldKind.Date:
                if (!DateOnly.TryParseExact(text, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out DateOnly date))
                    return "invalidDate";
                text = date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
                break;
            default:
                return "unsupportedKind";
        }

        values = [text];
        return null;
    }
}
