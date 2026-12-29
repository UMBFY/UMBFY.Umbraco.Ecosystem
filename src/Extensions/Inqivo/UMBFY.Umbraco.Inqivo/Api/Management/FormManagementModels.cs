using UMBFY.Umbraco.Inqivo.Application.Forms;
using UMBFY.Umbraco.Inqivo.Domain.Forms;

namespace UMBFY.Umbraco.Inqivo.Api.Management;

// Authenticated editor DTOs, not persistence rows or visitor payloads.
public sealed record SiteRootResponse(Guid Key, string Name);
public sealed record PageResponse<T>(long Total, IReadOnlyList<T> Items);
public sealed record FormSummaryResponse(Guid Id, Guid SiteRootKey, string DisplayName, int Revision,
    int? PublishedVersionNumber, DateTime CreatedUtc, DateTime UpdatedUtc, DateTime? ArchivedUtc);
public sealed record FormOptionModel(Guid Id, string Label);
public sealed record FormFieldModel(Guid Id, string Kind, string Label, bool Required, string HelpText, IReadOnlyList<FormOptionModel> Options);
public sealed record FormDefinitionModel(string SubmitLabel, string SuccessMessage, IReadOnlyList<FormFieldModel> Fields);
public sealed record FormDraftResponse(FormSummaryResponse Summary, FormDefinitionModel Definition);
public sealed record FormVersionSummaryResponse(Guid Id, int Number, string DisplayName, DateTime PublishedUtc);
public sealed record FormVersionResponse(FormVersionSummaryResponse Summary, FormDefinitionModel Definition);
public sealed record CreateFormRequest(string DisplayName, string TemplateKey);
public sealed record SaveFormRequest(int ExpectedRevision, string DisplayName, FormDefinitionModel Definition);
public sealed record FormRevisionRequest(int ExpectedRevision);
public sealed record FormIssueResponse(string Path, string Code);
public sealed record FormErrorResponse(string Code, IReadOnlyList<FormIssueResponse> Issues);

internal static class FormManagementMapper
{
    private static readonly IReadOnlyDictionary<string, FormFieldKind> Kinds =
        Enum.GetValues<FormFieldKind>().ToDictionary(KindName, StringComparer.Ordinal);

    private static string KindName(FormFieldKind kind) => System.Text.Json.JsonNamingPolicy.CamelCase.ConvertName(kind.ToString());

    internal static FormSummaryResponse Summary(FormSummary form) => new(form.Id, form.SiteRootKey, form.DisplayName,
        form.Revision, form.PublishedVersionNumber, Utc(form.CreatedUtc), Utc(form.UpdatedUtc), form.ArchivedUtc is { } archived ? Utc(archived) : null);

    internal static FormVersionSummaryResponse Summary(FormVersionSummary version) =>
        new(version.Id, version.Number, version.DisplayName, Utc(version.PublishedUtc));

    private static DateTime Utc(DateTime value) => DateTime.SpecifyKind(value, DateTimeKind.Utc);

    internal static FormDraftResponse Draft(FormDraft draft) => new(Summary(draft.Summary), Definition(draft.Definition));

    internal static FormVersionResponse Version(FormVersion version) => new(Summary(version.Summary), Definition(version.Definition));

    internal static FormDefinitionModel Definition(FormDefinition definition) => new(definition.SubmitLabel, definition.SuccessMessage,
        definition.Fields.Select(field => new FormFieldModel(field.Id, KindName(field.Kind), field.Label, field.Required, field.HelpText,
            field.Options.Select(option => new FormOptionModel(option.Id, option.Label)).ToArray())).ToArray());

    // Do not silently normalize malformed nested elements or unsupported kind strings.
    internal static FormDefinition ToDomain(FormDefinitionModel definition) => new(definition.SubmitLabel, definition.SuccessMessage,
        definition.Fields?.Select(field => field is null ? null! : new FormField(
            field.Id, field.Kind is not null && Kinds.TryGetValue(field.Kind, out FormFieldKind kind) ? kind : (FormFieldKind)(-1),
            field.Label, field.Required, field.HelpText,
            field.Options?.Select(option => option is null ? null! : new FormOption(option.Id, option.Label)).ToArray()!)).ToArray()!);
}
