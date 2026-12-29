using UMBFY.Umbraco.Inqivo.Api.Management;
using UMBFY.Umbraco.Inqivo.Domain.Forms;
using Xunit;

namespace UMBFY.Umbraco.Inqivo.Tests;

public sealed class FormManagementMapperTests
{
    [Fact]
    public void MapsTemplateWithStableFieldIdsAndStringKinds()
    {
        FormDefinition definition = FormTemplates.Create("contact")!;
        FormDefinitionModel model = FormManagementMapper.Definition(definition);
        Assert.Equal(new[] { "shortText", "email", "longText" }, model.Fields.Select(field => field.Kind));
        FormDefinition restored = FormManagementMapper.ToDomain(model);
        Assert.Equal(definition.Fields.Select(field => field.Id), restored.Fields.Select(field => field.Id));
        Assert.Equal(definition.Fields.Select(field => field.Kind), restored.Fields.Select(field => field.Kind));
        Assert.Empty(FormDefinitionValidator.Validate("Contact", restored));
    }

    [Theory]
    [InlineData("0")]
    [InlineData("ShortText")]
    [InlineData("unsupported")]
    public void UnknownKindIsRejectedRatherThanNormalized(string kind)
    {
        var model = new FormDefinitionModel("Submit", "Thanks",
            [new(Guid.NewGuid(), kind, "Name", true, string.Empty, [])]);
        Assert.Contains(FormDefinitionValidator.Validate("Form", FormManagementMapper.ToDomain(model)), issue => issue.Code == "unsupportedKind");
    }

    [Fact]
    public void InvalidNullFieldOrOptionIsNotSilentlyDropped()
    {
        var model = new FormDefinitionModel("Submit", "Thanks",
            [null!, new(Guid.NewGuid(), "select", "Choose", true, string.Empty, [null!])]);
        var issues = FormDefinitionValidator.Validate("Form", FormManagementMapper.ToDomain(model));
        Assert.Contains(issues, issue => issue.Path == "fields[0]" && issue.Code == "required");
        Assert.Contains(issues, issue => issue.Path == "fields[1].options[0]" && issue.Code == "required");
    }
}
