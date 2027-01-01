using Microsoft.AspNetCore.Http;
using UMBFY.Umbraco.Inqivo.Application.Submissions;
using UMBFY.Umbraco.Inqivo.Domain.Forms;
using UMBFY.Umbraco.Inqivo.Domain.Submissions;

namespace UMBFY.Umbraco.Inqivo.PublicForms;

internal sealed record PublicFormFeedback(PublicFormContext Context, PublicFormPublication Publication, string Token, bool Success,
    IReadOnlyList<SubmissionIssue> Issues, IReadOnlyList<SubmissionFieldInput> Fields)
{
    internal static readonly object ItemKey = new();
    public override string ToString() => nameof(PublicFormFeedback);
}

/// <summary>Razor rendering model; visitor values never leave the request through logs or TempData.</summary>
public sealed class PublicFormView
{
    internal PublicFormView(PublicFormPublication publication, string token, string action, PublicFormFeedback? feedback)
    {
        Publication = publication;
        Token = token;
        Action = action;
        Feedback = feedback;
    }

    internal PublicFormPublication Publication { get; }
    internal string Token { get; }
    internal string Action { get; }
    internal PublicFormFeedback? Feedback { get; }
    internal string DomId { get; } = "inqivo-" + Guid.NewGuid().ToString("N");
    internal bool Success => Feedback?.Success == true;
    internal bool HasErrors => Feedback is { Success: false };

    internal string FieldDomId(Guid fieldId) => DomId + "-" + fieldId.ToString("N");

    // A summary link must target the actual focusable control, including the first option in a group.
    internal string ErrorTarget(FormField field) =>
        (field.Kind is FormFieldKind.Radio or FormFieldKind.Checkboxes) && field.Options.Count > 0
            ? FieldDomId(field.Id) + "-" + field.Options[0].Id.ToString("N")
            : FieldDomId(field.Id);

    internal IReadOnlyList<string> Values(Guid id) =>
        Feedback?.Fields.FirstOrDefault(field => field.FieldId == id)?.Values ?? [];

    internal string? Error(Guid id) =>
        Feedback?.Issues.FirstOrDefault(issue => issue.FieldId == id) is { } issue ? Message(issue.Code) : null;

    internal static string Message(string code) => code switch
    {
        "required" => "This field is required.",
        "tooLong" => "Please enter a shorter value.",
        "invalidEmail" => "Enter a valid email address.",
        "invalidTelephone" => "Enter a valid telephone number.",
        "invalidNumber" => "Enter a valid number without grouping separators.",
        "invalidDate" => "Enter a valid date.",
        "invalidOption" or "invalidCardinality" => "Choose a valid option.",
        _ => "Check this value and try again.",
    };

    internal static int MaxLength(FormFieldKind kind) => kind switch
    {
        FormFieldKind.ShortText => SubmissionValueValidator.MaxShortText,
        FormFieldKind.LongText => SubmissionValueValidator.MaxLongText,
        FormFieldKind.Email => SubmissionValueValidator.MaxEmail,
        FormFieldKind.Telephone => SubmissionValueValidator.MaxTelephone,
        _ => 64,
    };

    internal static void NoStore(HttpResponse response)
    {
        response.Headers.CacheControl = "private, no-store";
        response.OnStarting(() =>
        {
            response.Headers.CacheControl = "private, no-store";
            return Task.CompletedTask;
        });
    }
}
