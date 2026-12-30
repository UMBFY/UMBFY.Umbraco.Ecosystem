using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Extensions;
using UMBFY.Umbraco.Inqivo.Application.Submissions;

namespace UMBFY.Umbraco.Inqivo.PublicForms;

internal sealed record PublicPage(Guid PageKey, Guid SiteRootKey, string Culture, string Origin, string TargetHash)
{
    internal SubmissionSite Site => new(SiteRootKey);

    internal static PublicPage? Create(Guid page, Guid root, string? culture, HttpRequest request)
    {
        string target = request.GetEncodedPathAndQuery();
        if (page == Guid.Empty || root == Guid.Empty || culture is null or { Length: > 100 }
            || string.IsNullOrWhiteSpace(culture) || !request.Host.HasValue
            || target.Length > 2048 || !target.StartsWith('/') || target.StartsWith("//", StringComparison.Ordinal)
            || request.Scheme is not ("https" or "http"))
            return null;
        string origin = request.Scheme + "://" + request.Host.ToUriComponent();
        if (!Uri.TryCreate(origin, UriKind.Absolute, out Uri? uri) || uri.UserInfo.Length != 0 || uri.AbsolutePath != "/")
            return null;
        return new(page, root, culture, uri.GetLeftPart(UriPartial.Authority),
            Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(target))));
    }
}

internal sealed record PublicFormContext(PublicPage Page, Guid FormId, Guid VersionId, Guid IdempotencyKey, string Instance)
{
    public override string ToString() => nameof(PublicFormContext);
}

internal sealed class PublicFormTokens(IDataProtectionProvider provider)
{
    internal const int MaxTokenLength = 4096;
    private readonly ITimeLimitedDataProtector _protector = provider
        .CreateProtector("UMBFY.Inqivo.PublicForm.v1").ToTimeLimitedDataProtector();

    internal string Create(PublicFormContext context) =>
        _protector.Protect(JsonSerializer.Serialize(context), TimeSpan.FromMinutes(30));

    internal PublicFormContext? Read(string token, PublicPage page)
    {
        if (string.IsNullOrWhiteSpace(token) || token.Length > MaxTokenLength)
            return null;
        try
        {
            PublicFormContext? value = JsonSerializer.Deserialize<PublicFormContext>(_protector.Unprotect(token));
            return value is not null && value.Page == page && value.FormId != Guid.Empty && value.VersionId != Guid.Empty
                && value.IdempotencyKey != Guid.Empty && IsInstance(value.Instance) ? value : null;
        }
        catch (Exception ex) when (ex is CryptographicException or JsonException or FormatException)
        {
            return null;
        }
    }

    internal static bool IsInstance(string? value) =>
        value is { Length: > 0 and <= 64 } && value.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_');
}
