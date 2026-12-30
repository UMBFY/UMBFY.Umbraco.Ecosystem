namespace UMBFY.Umbraco.Inqivo.Domain.Forms;

/// <summary>Internal definition format; the public renderer consumes only the current immutable publication.</summary>
internal enum FormFieldKind
{
    ShortText,
    LongText,
    Email,
    Telephone,
    Number,
    Date,
    Checkbox,
    Select,
    Radio,
    Checkboxes,
    Consent,
}

internal sealed record FormOption(Guid Id, string Label);

/// <summary>Field and option IDs identify values independently of display labels and order.</summary>
internal sealed record FormField(
    Guid Id,
    FormFieldKind Kind,
    string Label,
    bool Required,
    string HelpText,
    IReadOnlyList<FormOption> Options);

internal sealed record FormDefinition(string SubmitLabel, string SuccessMessage, IReadOnlyList<FormField> Fields)
{
    public static FormDefinition Empty() => new("Submit", "Thank you for your enquiry.", []);
}

internal sealed record FormValidationIssue(string Path, string Code);
