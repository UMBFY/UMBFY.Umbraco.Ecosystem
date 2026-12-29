namespace UMBFY.Umbraco.Inqivo.Domain.Forms;

/// <summary>In-memory starter definitions. Every use creates fresh field identities; nothing is seeded to the DB.</summary>
internal static class FormTemplates
{
    public static IReadOnlyList<string> Keys => ["blank", "contact", "lead-inquiry"];

    public static FormDefinition? Create(string key) => key switch
    {
        "blank" => FormDefinition.Empty(),
        "contact" => FormDefinition.Empty() with
        {
            Fields =
            [
                Field(FormFieldKind.ShortText, "Name", true),
                Field(FormFieldKind.Email, "Email", true),
                Field(FormFieldKind.LongText, "Message", true),
            ],
        },
        "lead-inquiry" => FormDefinition.Empty() with
        {
            Fields =
            [
                Field(FormFieldKind.ShortText, "Name", true),
                Field(FormFieldKind.Email, "Email", true),
                Field(FormFieldKind.Telephone, "Phone", false),
                Field(FormFieldKind.ShortText, "Company", false),
                Field(FormFieldKind.LongText, "How can we help?", true),
            ],
        },
        _ => null,
    };

    private static FormField Field(FormFieldKind kind, string label, bool required) =>
        new(Guid.NewGuid(), kind, label, required, string.Empty, []);
}
