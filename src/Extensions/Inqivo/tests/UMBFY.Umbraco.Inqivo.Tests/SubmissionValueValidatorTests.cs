using System.Text.Json;
using UMBFY.Umbraco.Inqivo.Domain.Forms;
using UMBFY.Umbraco.Inqivo.Domain.Submissions;
using Xunit;

namespace UMBFY.Umbraco.Inqivo.Tests;

public sealed class SubmissionValueValidatorTests
{
    [Fact]
    public void EverySupportedKindNormalizesAgainstThePublication()
    {
        FormOption first = new(Guid.NewGuid(), "Sales");
        FormOption second = new(Guid.NewGuid(), "Support");
        FormField[] fields =
        [
            Field(FormFieldKind.ShortText), Field(FormFieldKind.LongText), Field(FormFieldKind.Email),
            Field(FormFieldKind.Telephone), Field(FormFieldKind.Number), Field(FormFieldKind.Date),
            Field(FormFieldKind.Checkbox), Field(FormFieldKind.Select, options: [first, second]),
            Field(FormFieldKind.Radio, options: [first, second]),
            Field(FormFieldKind.Checkboxes, options: [first, second]), Field(FormFieldKind.Consent),
        ];
        FormDefinition definition = FormDefinition.Empty() with { Fields = fields };
        SubmissionFieldInput[] input =
        [
            new(fields[0].Id, [" Ana "]), new(fields[1].Id, ["First\r\nSecond"]),
            new(fields[2].Id, ["ana@example.invalid"]), new(fields[3].Id, ["+44 (123) 456-7890"]),
            new(fields[4].Id, ["+001.2500"]), new(fields[5].Id, ["2026-02-28"]),
            new(fields[6].Id, ["true"]), new(fields[7].Id, [second.Id.ToString("D").ToUpperInvariant()]),
            new(fields[8].Id, [first.Id.ToString("D")]), new(fields[9].Id, [second.Id.ToString("D"), first.Id.ToString("D")]),
            new(fields[10].Id, ["true"]),
        ];

        NormalizedSubmission result = Valid(definition, input);
        using JsonDocument json = JsonDocument.Parse(result.ValuesJson);
        var rows = json.RootElement.EnumerateArray().ToArray();
        Assert.Equal(fields.Select(f => f.Id), rows.Select(row => row.GetProperty("fieldId").GetGuid()));
        string[] ValuesAt(int index) => rows[index].GetProperty("values").EnumerateArray().Select(v => v.GetString()!).ToArray();
        Assert.Equal(new[] { "Ana" }, ValuesAt(0));
        Assert.Equal(new[] { "First\nSecond" }, ValuesAt(1));
        Assert.Equal(new[] { "ana@example.invalid" }, ValuesAt(2));
        Assert.Equal(new[] { "+44 (123) 456-7890" }, ValuesAt(3));
        Assert.Equal(new[] { "1.25" }, ValuesAt(4));
        Assert.Equal(new[] { "2026-02-28" }, ValuesAt(5));
        Assert.Equal(new[] { "true" }, ValuesAt(6));
        Assert.Equal(new[] { second.Id.ToString("D") }, ValuesAt(7));
        Assert.Equal(new[] { first.Id.ToString("D") }, ValuesAt(8));
        Assert.Equal(new[] { first.Id.ToString("D"), second.Id.ToString("D") }, ValuesAt(9));
        Assert.Equal(new[] { "true" }, ValuesAt(10));
        ConsentEvidence consent = Assert.Single(result.Consents);
        Assert.Equal((fields[10].Id, true, fields[10].Label, fields[10].HelpText),
            (consent.FieldId, consent.Granted, consent.Label, consent.HelpText));

        input[4] = new(fields[4].Id, ["1.25"]);
        input[9] = new(fields[9].Id, [first.Id.ToString("D"), second.Id.ToString("D")]);
        Assert.Equal(result.ValuesJson, Valid(definition, input.Reverse().ToArray()).ValuesJson);
        Assert.DoesNotContain("ana@example.invalid", result.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void UncheckedOptionalConsentNeverBecomesAnAffirmativeGrant()
    {
        FormField consent = Field(FormFieldKind.Consent, required: false);
        FormField optional = Field(FormFieldKind.ShortText, required: false);
        FormField checkbox = Field(FormFieldKind.Checkbox, required: false);
        FormDefinition definition = FormDefinition.Empty() with { Fields = [consent, optional, checkbox] };
        NormalizedSubmission missing = Valid(definition, []);
        Assert.False(Assert.Single(missing.Consents).Granted);
        Assert.Equal(missing.ValuesJson, Valid(definition,
            [new(consent.Id, ["false"]), new(optional.Id, [" "]), new(checkbox.Id, ["false"])]).ValuesJson);
        using JsonDocument json = JsonDocument.Parse(missing.ValuesJson);
        Assert.Equal(new[] { consent.Id, checkbox.Id }, json.RootElement.EnumerateArray().Select(v => v.GetProperty("fieldId").GetGuid()));
    }

    [Theory]
    [InlineData("Email", "Name <ana@example.invalid>", "invalidEmail")]
    [InlineData("Email", "not-an-email", "invalidEmail")]
    [InlineData("Number", "1,234.56", "invalidNumber")]
    [InlineData("Number", "1e3", "invalidNumber")]
    [InlineData("Number", "0.123456789012345678901234567891", "invalidNumber")]
    [InlineData("Date", "2026-02-29", "invalidDate")]
    [InlineData("Date", "31/12/2026", "invalidDate")]
    [InlineData("Telephone", "Call me", "invalidTelephone")]
    [InlineData("Telephone", "12+34", "invalidTelephone")]
    [InlineData("Checkbox", "yes", "invalidBoolean")]
    [InlineData("Consent", "false", "required")]
    [InlineData("ShortText", " ", "required")]
    [InlineData("ShortText", "one\ntwo", "invalidText")]
    [InlineData("LongText", "a\0b", "invalidText")]
    public void RejectsInvalidScalarValuesWithoutEchoingThem(string kind, string input, string expected)
    {
        FormField field = Field(Enum.Parse<FormFieldKind>(kind));
        FormDefinition definition = FormDefinition.Empty() with { Fields = [field] };
        SubmissionValidation result = SubmissionValueValidator.Normalize(definition, [new(field.Id, [input])]);
        Assert.Null(result.Value);
        Assert.Equal(new SubmissionIssue(field.Id, expected), Assert.Single(result.Issues));
    }

    [Fact]
    public void RejectsUnknownDuplicateMissingAndUnboundedValues()
    {
        FormOption option = new(Guid.NewGuid(), "One");
        FormField choice = Field(FormFieldKind.Checkboxes, options: [option]);
        FormField text = Field(FormFieldKind.ShortText);
        FormDefinition definition = FormDefinition.Empty() with { Fields = [choice, text] };
        Assert.Contains(SubmissionValueValidator.Normalize(definition, []).Issues, i => i.FieldId == text.Id && i.Code == "required");
        Assert.Contains(SubmissionValueValidator.Normalize(definition, [new(text.Id, ["a", "b"])]).Issues, i => i.Code == "invalidCardinality");
        Assert.Contains(SubmissionValueValidator.Normalize(definition, [new(text.Id, ["a"]), new(text.Id, ["b"])]).Issues, i => i.Code == "invalidOrDuplicateField");
        Assert.Contains(SubmissionValueValidator.Normalize(definition, [new(Guid.NewGuid(), ["a"])]).Issues, i => i.Code == "unknownField");
        Assert.Contains(SubmissionValueValidator.Normalize(definition, [new(choice.Id, ["One"])]).Issues, i => i.Code == "invalidOption");
        Assert.Contains(SubmissionValueValidator.Normalize(definition, [new(choice.Id, [option.Id.ToString("D"), option.Id.ToString("D")])]).Issues, i => i.Code == "invalidOption");
        Assert.Contains(SubmissionValueValidator.Normalize(definition, [new(text.Id, [new string('a', SubmissionValueValidator.MaxShortText + 1)])]).Issues, i => i.Code == "tooLong");
        Assert.Equal("tooLong", SubmissionValueValidator.CheckShape([new(text.Id, [new string('a', SubmissionValueValidator.MaxLongText + 1)])])?.Code);
        Assert.Equal("invalidText", SubmissionValueValidator.CheckShape([new(text.Id, ["\uD800"])])?.Code);
        Assert.Equal("tooManyFields", SubmissionValueValidator.CheckShape(Enumerable.Range(0, 101).Select(_ => new SubmissionFieldInput(Guid.NewGuid(), [])).ToArray())?.Code);
    }

    [Fact]
    public void BoundsInputAndCanonicalJsonSeparately()
    {
        FormField[] fields = Enumerable.Range(0, 30).Select(_ => Field(FormFieldKind.LongText)).ToArray();
        var data = fields.Select(f => new SubmissionFieldInput(f.Id, [new string('a', 5000)])).ToArray();
        Assert.Equal("tooLarge", SubmissionValueValidator.CheckShape(data)?.Code);

        FormField[] unicodeFields = fields.Take(8).ToArray();
        var unicode = unicodeFields.Select(f => new SubmissionFieldInput(f.Id, [new string('é', 5000)])).ToArray();
        Assert.Null(SubmissionValueValidator.CheckShape(unicode));
        SubmissionValidation normalized = SubmissionValueValidator.Normalize(FormDefinition.Empty() with { Fields = unicodeFields }, unicode);
        Assert.Null(normalized.Value);
        Assert.Equal("tooLarge", Assert.Single(normalized.Issues).Code);
    }

    private static FormField Field(FormFieldKind kind, bool required = true, IReadOnlyList<FormOption>? options = null) =>
        new(Guid.NewGuid(), kind, "Test " + kind, required, "Sample help", options ?? []);

    private static NormalizedSubmission Valid(FormDefinition definition, IReadOnlyList<SubmissionFieldInput> fields)
    {
        SubmissionValidation result = SubmissionValueValidator.Normalize(definition, fields);
        Assert.Empty(result.Issues);
        return Assert.IsType<NormalizedSubmission>(result.Value);
    }
}
