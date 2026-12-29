namespace UMBFY.Umbraco.Inqivo.Domain.Forms;

internal static class FormDefinitionValidator
{
    internal const int MaxFields = 100;
    internal const int MaxOptions = 100;
    internal const int MaxLabelLength = 200;
    internal const int MaxHelpLength = 1000;
    internal const int MaxMessageLength = 1000;

    /// <summary>Drafts may be empty, but all existing fields must be well formed. Publish requires an input.</summary>
    public static IReadOnlyList<FormValidationIssue> Validate(string? displayName, FormDefinition? definition, bool publishing = false)
    {
        var issues = new List<FormValidationIssue>();
        Text(issues, "displayName", displayName, MaxLabelLength, required: true);
        if (definition is null)
        {
            issues.Add(new("definition", "required"));
            return issues;
        }

        Text(issues, "submitLabel", definition.SubmitLabel, MaxLabelLength, required: true);
        Text(issues, "successMessage", definition.SuccessMessage, MaxMessageLength, required: true);
        if (definition.Fields is null)
        {
            issues.Add(new("fields", "required"));
            return issues;
        }

        if (publishing && definition.Fields.Count == 0)
            issues.Add(new("fields", "publishRequiresField"));

        if (definition.Fields.Count > MaxFields)
        {
            issues.Add(new("fields", "tooMany"));
            return issues;
        }

        var ids = new HashSet<Guid>();
        for (int i = 0; i < definition.Fields.Count; i++)
        {
            FormField? field = definition.Fields[i];
            string path = $"fields[{i}]";
            if (field is null)
            {
                issues.Add(new(path, "required"));
                continue;
            }

            if (field.Id == Guid.Empty || !ids.Add(field.Id))
                issues.Add(new(path + ".id", "invalidOrDuplicateId"));

            if (!Enum.IsDefined(field.Kind))
                issues.Add(new(path + ".kind", "unsupportedKind"));

            Text(issues, path + ".label", field.Label, MaxLabelLength, required: true);
            Text(issues, path + ".helpText", field.HelpText, MaxHelpLength, required: false);

            if (field.Options is null)
            {
                issues.Add(new(path + ".options", "required"));
                continue;
            }

            bool choice = field.Kind is FormFieldKind.Select or FormFieldKind.Radio or FormFieldKind.Checkboxes;
            if (choice && field.Options.Count == 0)
                issues.Add(new(path + ".options", "choiceRequiresOption"));
            if (!choice && field.Options.Count != 0)
                issues.Add(new(path + ".options", "unexpectedOptions"));

            if (field.Options.Count > MaxOptions)
            {
                issues.Add(new(path + ".options", "tooMany"));
                continue;
            }

            var optionIds = new HashSet<Guid>();
            var labels = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int j = 0; j < field.Options.Count; j++)
            {
                FormOption? option = field.Options[j];
                string optionPath = $"{path}.options[{j}]";
                if (option is null)
                {
                    issues.Add(new(optionPath, "required"));
                    continue;
                }

                if (option.Id == Guid.Empty || !optionIds.Add(option.Id))
                    issues.Add(new(optionPath + ".id", "invalidOrDuplicateId"));
                Text(issues, optionPath + ".label", option.Label, MaxLabelLength, required: true);
                if (!string.IsNullOrWhiteSpace(option.Label) && !labels.Add(option.Label.Trim()))
                    issues.Add(new(optionPath + ".label", "duplicateOptionLabel"));
            }
        }

        return issues;
    }

    private static void Text(List<FormValidationIssue> issues, string path, string? value, int maxLength, bool required)
    {
        if (value is null || (required && string.IsNullOrWhiteSpace(value)))
        {
            issues.Add(new(path, "required"));
            return;
        }

        if (value.Length > maxLength)
            issues.Add(new(path, "tooLong"));

        // Values are plain text and must be HTML-encoded by any future renderer. Reject control characters other
        // than text formatting characters, not arbitrary natural-language punctuation or Unicode.
        if (value.Any(c => char.IsControl(c) && c is not ('\r' or '\n' or '\t')))
            issues.Add(new(path, "invalidText"));
    }
}
