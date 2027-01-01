using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Primitives;
using UMBFY.Umbraco.Inqivo.Application.Submissions;
using UMBFY.Umbraco.Inqivo.Domain.Forms;
using UMBFY.Umbraco.Inqivo.PublicForms;
using Xunit;

namespace UMBFY.Umbraco.Inqivo.Tests;

public sealed class PublicFormSecurityTests
{
    [Fact]
    public void ErrorTargetsAreFocusableFieldOrFirstChoiceAndUniquePerPlacement()
    {
        var text = new FormField(Guid.NewGuid(), FormFieldKind.ShortText, "Name", true, "", []);
        var first = new FormOption(Guid.NewGuid(), "First");
        var second = new FormOption(Guid.NewGuid(), "Second");
        var radio = new FormField(Guid.NewGuid(), FormFieldKind.Radio, "Radio", true, "", [first, second]);
        var checkboxes = new FormField(Guid.NewGuid(), FormFieldKind.Checkboxes, "Choices", true, "", [first, second]);
        var publication = new PublicFormPublication(Guid.NewGuid(), Guid.NewGuid(), "Test",
            new("Submit", "Thank you", [text, radio, checkboxes]));
        var view = new PublicFormView(publication, "opaque", "/contact", null);
        var another = new PublicFormView(publication, "opaque", "/contact", null);

        Assert.Equal(view.FieldDomId(text.Id), view.ErrorTarget(text));
        foreach (FormField field in new[] { radio, checkboxes })
        {
            Assert.Equal(view.FieldDomId(field.Id) + "-" + first.Id.ToString("N"), view.ErrorTarget(field));
            Assert.NotEqual(view.ErrorTarget(field), another.ErrorTarget(field));
        }
        Assert.NotEqual(view.ErrorTarget(radio), view.ErrorTarget(checkboxes));
        Assert.NotEqual(view.ErrorTarget(text), another.ErrorTarget(text));
    }

    [Fact]
    public void TokensBindPageRootCultureOriginAndTargetAndExpire()
    {
        var provider = new EphemeralDataProtectionProvider();
        var tokens = new PublicFormTokens(provider);
        PublicPage page = new(Guid.NewGuid(), Guid.NewGuid(), "en-US", "https://example.invalid", "target");
        PublicFormContext context = new(page, Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), "contact");
        string token = tokens.Create(context);
        Assert.Equal(context, tokens.Read(token, page));
        Assert.Null(tokens.Read(token, page with { PageKey = Guid.NewGuid() }));
        Assert.Null(tokens.Read(token, page with { SiteRootKey = Guid.NewGuid() }));
        Assert.Null(tokens.Read(token, page with { Culture = "fr-FR" }));
        Assert.Null(tokens.Read(token, page with { Origin = "https://other.invalid" }));
        Assert.Null(tokens.Read(token, page with { TargetHash = "other" }));
        Assert.Null(tokens.Read("not-a-token", page));
        Assert.Null(tokens.Read("x" + token, page));
        Assert.Null(tokens.Read(new string('a', PublicFormTokens.MaxTokenLength + 1), page));
        Assert.Null(new PublicFormTokens(new EphemeralDataProtectionProvider()).Read(token, page));

        string expired = provider.CreateProtector("UMBFY.Inqivo.PublicForm.v1").ToTimeLimitedDataProtector()
            .Protect(JsonSerializer.Serialize(context), DateTimeOffset.UtcNow.AddMinutes(-1));
        Assert.Null(tokens.Read(expired, page));
        Assert.False(PublicFormTokens.IsInstance("bad instance"));
    }

    [Fact]
    public void TransportRejectsDuplicatesHoneypotUnexpectedFieldsAndOversizeValues()
    {
        Guid field = Guid.NewGuid();
        string name = PublicFormTransport.FieldPrefix + field.ToString("D");
        Dictionary<string, StringValues> Valid() => new(StringComparer.Ordinal)
        {
            [PublicFormTransport.ContextName] = "protected",
            [PublicFormTransport.TrapName] = "",
            ["ufprt"] = "route",
            ["__RequestVerificationToken"] = "csrf",
            [name] = new StringValues(new[] { "first", "second" }),
        };
        PublicFormPost? Parse(Dictionary<string, StringValues> values) =>
            PublicFormTransport.Parse(new FormCollection(values), "__RequestVerificationToken");

        Assert.Equal(field, Assert.Single(Parse(Valid())!.Fields).FieldId);
        var posted = Valid();
        posted[PublicFormTransport.ContextName] = new StringValues(new[] { "first", "second" });
        Assert.Null(Parse(posted));
        posted = Valid();
        posted[PublicFormTransport.TrapName] = "bot";
        Assert.Null(Parse(posted));
        posted = Valid();
        posted["siteRootKey"] = Guid.NewGuid().ToString();
        Assert.Null(Parse(posted));
        posted = Valid();
        posted[name] = new string('x', 5001);
        Assert.Null(Parse(posted));
        posted = Valid();
        posted[name.ToUpperInvariant()] = "duplicate";
        Assert.Null(Parse(posted));
        posted = Valid();
        posted.Remove("__RequestVerificationToken");
        Assert.Null(Parse(posted));
    }

    [Fact]
    public void TransportRejectsCrossOriginAndUnboundedRequests()
    {
        var request = new DefaultHttpContext().Request;
        request.Scheme = "https";
        request.Host = new HostString("example.invalid");
        request.Path = "/contact";
        request.ContentLength = 10;
        request.ContentType = "application/x-www-form-urlencoded";
        PublicPage page = PublicPage.Create(Guid.NewGuid(), Guid.NewGuid(), "en-US", request)!;
        Assert.True(PublicFormTransport.IsAllowed(request, page));
        request.Headers.Origin = "https://other.invalid";
        Assert.False(PublicFormTransport.IsAllowed(request, page));
        request.Headers.Origin = page.Origin;
        request.Headers["Sec-Fetch-Site"] = "same-site";
        Assert.False(PublicFormTransport.IsAllowed(request, page));
        request.Headers["Sec-Fetch-Site"] = "same-origin";
        Assert.True(PublicFormTransport.IsAllowed(request, page));
        request.ContentType = "multipart/form-data";
        Assert.False(PublicFormTransport.IsAllowed(request, page));
        request.ContentType = "application/x-www-form-urlencoded";
        request.ContentLength = null;
        Assert.False(PublicFormTransport.IsAllowed(request, page));
        request.ContentLength = PublicFormTransport.MaxBodyBytes + 1;
        Assert.False(PublicFormTransport.IsAllowed(request, page));
    }

    [Fact]
    public void RateGateBoundsEachSourceAndWholeNodeThenResets()
    {
        var clock = new TestClock();
        var gate = new PublicFormRateGate(clock);
        IPAddress address = IPAddress.Parse("192.0.2.1");
        for (int i = 0; i < PublicFormRateGate.SourceLimit; i++)
            Assert.True(gate.TryAcquire(address));
        Assert.False(gate.TryAcquire(address.MapToIPv6()));
        for (int i = PublicFormRateGate.SourceLimit; i < PublicFormRateGate.GlobalLimit; i++)
            Assert.True(gate.TryAcquire(IPAddress.Parse($"198.51.100.{i}")));
        Assert.False(gate.TryAcquire(IPAddress.Parse("203.0.113.1")));
        clock.Advance();
        Assert.True(gate.TryAcquire(address));
    }

    private sealed class TestClock : TimeProvider
    {
        private long _ticks;
        public override long GetTimestamp() => _ticks;
        internal void Advance() => _ticks += 61 * TimestampFrequency;
    }
}
