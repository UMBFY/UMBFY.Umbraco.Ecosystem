using Microsoft.AspNetCore.Http;
using Microsoft.Net.Http.Headers;
using UMBFY.Umbraco.Inqivo.Domain.Submissions;

namespace UMBFY.Umbraco.Inqivo.PublicForms;

internal sealed record PublicFormPost(string Token, IReadOnlyList<SubmissionFieldInput> Fields)
{
    public override string ToString() => nameof(PublicFormPost);
}

internal static class PublicFormTransport
{
    internal const int MaxBodyBytes = 512 * 1024;
    internal const string ContextName = "inqivo.context";
    internal const string TrapName = "inqivo.website";
    internal const string FieldPrefix = "inqivo.field.";

    internal static bool IsAllowed(HttpRequest request, PublicPage page)
    {
        if (request.ContentLength is not (> 0 and <= MaxBodyBytes)
            || !MediaTypeHeaderValue.TryParse(request.ContentType, out var contentType)
            || !string.Equals(contentType.MediaType.Value, "application/x-www-form-urlencoded", StringComparison.OrdinalIgnoreCase))
            return false;
        if (request.Headers.TryGetValue("Origin", out var origin)
            && (origin.Count != 1 || !string.Equals(origin[0], page.Origin, StringComparison.OrdinalIgnoreCase)))
            return false;
        if (request.Headers.TryGetValue("Sec-Fetch-Site", out var fetchSite)
            && (fetchSite.Count != 1 || fetchSite[0] is not ("same-origin" or "none")))
            return false;
        return true;
    }

    internal static PublicFormPost? Parse(IFormCollection form, string antiforgeryFieldName)
    {
        if (form.Files.Count != 0 || form.Count > 104
            || !form.TryGetValue(ContextName, out var token) || token.Count != 1
            || token[0] is not { Length: > 0 and <= PublicFormTokens.MaxTokenLength } context
            || !form.TryGetValue(TrapName, out var trap) || trap.Count != 1 || trap[0] != string.Empty
            || !form.TryGetValue("ufprt", out var route) || route.Count != 1 || string.IsNullOrEmpty(route[0])
            || !form.TryGetValue(antiforgeryFieldName, out var csrf) || csrf.Count != 1 || string.IsNullOrEmpty(csrf[0]))
            return null;

        var fields = new List<SubmissionFieldInput>();
        foreach (var item in form)
        {
            if (item.Key == ContextName || item.Key == TrapName || item.Key == "ufprt" || item.Key == antiforgeryFieldName)
                continue;
            if (!item.Key.StartsWith(FieldPrefix, StringComparison.Ordinal)
                || !Guid.TryParseExact(item.Key.AsSpan(FieldPrefix.Length), "D", out Guid id)
                || item.Key != FieldPrefix + id.ToString("D"))
                return null;
            fields.Add(new(id, item.Value.Select(value => value ?? string.Empty).ToArray()));
        }
        return SubmissionValueValidator.CheckShape(fields) is null ? new(context, fields) : null;
    }
}
