using UMBFY.Umbraco.Inqivo.Domain.Forms;
using Xunit;

namespace UMBFY.Umbraco.Inqivo.Tests;

public sealed class FormDefinitionTests
{
    [Fact]
    public void BlankDraftIsValid_ButCannotPublish()
    {
        FormDefinition draft = FormDefinition.Empty();
        Assert.Empty(FormDefinitionValidator.Validate("Contact", draft));
        Assert.Contains(FormDefinitionValidator.Validate("Contact", draft, publishing: true), e => e.Code == "publishRequiresField");
    }

    [Theory]
    [InlineData("contact")]
    [InlineData("lead-inquiry")]
    public void EachTemplateCreatesFreshFieldIds_AndCanPublish(string key)
    {
        FormDefinition first = Assert.IsType<FormDefinition>(FormTemplates.Create(key));
        FormDefinition second = Assert.IsType<FormDefinition>(FormTemplates.Create(key));

        Assert.Empty(FormDefinitionValidator.Validate("Example", first, publishing: true));
        Assert.Equal(first.Fields.Select(f => f.Kind), second.Fields.Select(f => f.Kind));
        Assert.Empty(first.Fields.Select(f => f.Id).Intersect(second.Fields.Select(f => f.Id)));
        Assert.Null(FormTemplates.Create("unknown"));
    }

    [Fact]
    public void FieldRenameAndReorderRoundTripPreservesStableIds()
    {
        FormDefinition initial = Assert.IsType<FormDefinition>(FormTemplates.Create("contact"));
        FormDefinition changed = initial with
        {
            Fields = [initial.Fields[2], initial.Fields[0] with { Label = "Full name" }, initial.Fields[1]],
        };

        Assert.True(FormDefinitionCodec.TryWrite(changed, out string json));
        Assert.True(FormDefinitionCodec.TryRead(1, json, out FormDefinition? decoded));
        Assert.NotNull(decoded);
        Assert.Equal(changed.Fields.Select(f => f.Id), decoded!.Fields.Select(f => f.Id));
        Assert.Equal("Full name", decoded.Fields[1].Label);
        Assert.Contains("\"longText\"", json, StringComparison.Ordinal);
    }

    [Fact]
    public void InvalidIdsUnknownKindsAndOptionsAreRejected()
    {
        Guid duplicate = Guid.NewGuid();
        FormDefinition draft = FormDefinition.Empty() with
        {
            Fields =
            [
                new(duplicate, FormFieldKind.Select, "Choice", true, "", []),
                new(duplicate, (FormFieldKind)999, "Unknown", false, "", []),
                new(Guid.Empty, FormFieldKind.Consent, "Consent", false, "", []),
                new(Guid.NewGuid(), FormFieldKind.Radio, "Radio", false, "", [new(Guid.Empty, "One"), new(Guid.NewGuid(), " one ")]),
                new(Guid.NewGuid(), FormFieldKind.Email, "Email", true, "", [new(Guid.NewGuid(), "Not a choice")]),
            ],
        };

        IReadOnlyList<FormValidationIssue> issues = FormDefinitionValidator.Validate("Test", draft);
        Assert.Contains(issues, e => e.Code == "choiceRequiresOption");
        Assert.Contains(issues, e => e.Code == "unsupportedKind");
        Assert.Contains(issues, e => e.Code == "invalidOrDuplicateId");
        Assert.Contains(issues, e => e.Code == "duplicateOptionLabel");
        Assert.Contains(issues, e => e.Code == "unexpectedOptions");
        Assert.False(FormDefinitionCodec.TryWrite(draft, out _));
    }

    [Fact]
    public void ChoiceOptionIdsAreStableAcrossRoundTrip()
    {
        Guid first = Guid.NewGuid();
        Guid second = Guid.NewGuid();
        FormDefinition definition = FormDefinition.Empty() with
        {
            Fields = [new(Guid.NewGuid(), FormFieldKind.Select, "Topic", true, "", [new(first, "Sales"), new(second, "Support")])],
        };
        Assert.True(FormDefinitionCodec.TryWrite(definition, out string json));
        Assert.True(FormDefinitionCodec.TryRead(1, json, out FormDefinition? decoded));
        Assert.Equal(new[] { first, second }, Assert.Single(decoded!.Fields).Options.Select(o => o.Id));
    }

    [Theory]
    [InlineData(2, "{\"submitLabel\":\"Send\",\"successMessage\":\"Thanks\",\"fields\":[]}")]
    [InlineData(1, "{}")]
    [InlineData(1, "{\"submitLabel\":\"Send\",\"successMessage\":\"Thanks\",\"fields\":[],\"unknown\":true}")]
    [InlineData(1, "{\"submitLabel\":\"Send\",\"successMessage\":\"Thanks\",\"fields\":null}")]
    [InlineData(1, "{bad-json")]
    public void InvalidOrUnsupportedStoredFormatsFailClosed(int version, string json)
    {
        Assert.False(FormDefinitionCodec.TryRead(version, json, out FormDefinition? decoded));
        Assert.Null(decoded);
    }

    [Fact]
    public void OversizedInputFailsBeforeParsing_AndFieldCountIsBounded()
    {
        Assert.False(FormDefinitionCodec.TryRead(1, new string('x', FormDefinitionCodec.MaxUtf8Bytes + 1), out _));
        FormDefinition tooMany = FormDefinition.Empty() with
        {
            Fields = Enumerable.Range(0, FormDefinitionValidator.MaxFields + 1)
                .Select(_ => new FormField(Guid.NewGuid(), FormFieldKind.ShortText, "Name", false, "", [])).ToArray(),
        };
        Assert.Contains(FormDefinitionValidator.Validate("Test", tooMany), e => e.Code == "tooMany");
        Assert.False(FormDefinitionCodec.TryWrite(tooMany, out _));
    }
}
