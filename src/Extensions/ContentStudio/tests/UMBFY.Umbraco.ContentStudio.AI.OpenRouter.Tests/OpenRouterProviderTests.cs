using System.Net;
using System.Text;
using System.Text.Json;
using UMBFY.Umbraco.ContentStudio.AI.Abstractions.Contracts;
using UMBFY.Umbraco.ContentStudio.AI.ChatCompletions;
using Xunit;

namespace UMBFY.Umbraco.ContentStudio.AI.OpenRouter.Tests;

public sealed class OpenRouterProviderTests
{
    private const string Key = "secret-key-0123456789";
    private const string Schema = """{"type":"object","properties":{"title":{"type":"string"}},"required":["title"],"additionalProperties":false}""";
    private const string Answer = """
        {"id":"r1","model":"maker/a","choices":[{"finish_reason":"stop","message":{"content":"{\"title\":\"Hi\"}"}}],
         "usage":{"prompt_tokens":12,"completion_tokens":5}}
        """;

    [Fact]
    public void Descriptor_AsksForAKeyAndNoAddress()
    {
        AiProviderDescriptor descriptor = Provider(new Handler("{}")).GetDescriptor();
        Assert.Equal("https://openrouter.ai/api/v1", descriptor.FixedEndpoint);
        Assert.Equal([AiAuthenticationMode.ApiKeyHeader], descriptor.AuthenticationModes);
        // The setup shows the first option when nothing is chosen yet, so it has to be the one that is used then.
        Assert.Equal("protected", descriptor.ConfigurationFields.Single(f => f.FieldId == "contentPrivacy").Options![0].Value);
    }

    [Theory]
    [InlineData(null, "deny")]
    [InlineData("", "deny")]
    [InlineData("protected", "deny")]
    [InlineData("something-else", "deny")]
    [InlineData("any", "allow")]
    public async Task Content_OnlyGoesToServicesThatMayKeepIt_WhenSomebodyChoseThat(string? choice, string expected)
    {
        Dictionary<string, string> settings = new() { ["imageModel"] = "maker/pictures" };
        if (choice is not null)
            settings["contentPrivacy"] = choice;

        var text = new Handler(Answer);
        await Generate(text, settings: settings);
        var picture = new Handler("""{"data":[{"b64_json":"AAAA"}]}""");
        await Provider(picture).GenerateImageAsync(
            Connection(settings: settings), new AiImageGenerationRequest("c", "A bicycle", AiImageShape.Landscape, TimeSpan.FromSeconds(5)));

        foreach (Handler handler in new[] { text, picture })
        {
            using JsonDocument body = JsonDocument.Parse(Assert.Single(handler.Bodies)!);
            Assert.Equal(expected, body.RootElement.GetProperty("provider").GetProperty("data_collection").GetString());
        }
    }

    [Fact]
    public async Task Structured_EnforcesTheSchema_AndAlsoDescribesIt()
    {
        var handler = new Handler(Answer);
        AiStructuredGenerationResult result = await Generate(handler);

        Assert.Equal("""{"title":"Hi"}""", result.OutputJson);
        Assert.Equal("https://openrouter.ai/api/v1/chat/completions", Assert.Single(handler.Uris));
        Assert.Equal("Bearer " + Key, handler.Authorization);
        using JsonDocument body = JsonDocument.Parse(Assert.Single(handler.Bodies)!);
        Assert.Equal("json_schema", body.RootElement.GetProperty("response_format").GetProperty("type").GetString());
        Assert.Contains("\"additionalProperties\":false", body.RootElement.GetProperty("messages")[0].GetProperty("content").GetString());
    }

    [Theory]
    [InlineData("https://evil.example/api/v1")]
    [InlineData("http://openrouter.ai/api/v1")]
    [InlineData("https://openrouter.ai.evil.example/api/v1")]
    public async Task TheKey_IsNeverSentToAnotherAddress(string endpoint)
    {
        var handler = new Handler(Answer);
        AiProviderException ex = await Assert.ThrowsAsync<AiProviderException>(() => Generate(handler, endpoint));
        Assert.Equal(AiProviderErrorKind.Configuration, ex.Error.Kind);
        Assert.False((await Provider(handler).TestConnectionAsync(Connection(endpoint))).Healthy);
        Assert.Empty(handler.Uris);
    }

    [Fact]
    public async Task ConnectionTest_AsksAboutTheKey_BecauseTheModelListIsPublic()
    {
        var handler = new Handler("""{"data":{}}""");
        Assert.True((await Provider(handler).TestConnectionAsync(Connection())).Healthy);
        Assert.Equal("https://openrouter.ai/api/v1/key", Assert.Single(handler.Uris));

        AiProviderHealthResult refused = await Provider(new Handler("""{"error":{"message":"No cookie auth credentials found"}}""", HttpStatusCode.Unauthorized))
            .TestConnectionAsync(Connection());
        Assert.Equal((false, "OpenRouter did not accept the key."), (refused.Healthy, refused.Message));
    }

    [Fact]
    public async Task Models_AreTextAndPictureModels_WithoutDoublesAndBatchVariants()
    {
        const string free = "\"pricing\":{\"prompt\":\"0\",\"completion\":\"0\"}";
        var handler = new Handler(uri => uri.Query.Length == 0
            ? "{\"data\":[{\"id\":\"maker/a:free\"," + free + "},{\"id\":\"maker/a:batch\"},{\"id\":\"maker/both\"}]}"
            : "{\"data\":[{\"id\":\"maker/both\"},{\"id\":\"maker/pictures\",\"architecture\":{\"output_modalities\":[\"image\"]},"
                + "\"pricing\":{\"prompt\":\"0\",\"completion\":\"0\",\"image_output\":\"0.00003\"}}]}");

        IReadOnlyList<AiModelDescriptor> models = await Provider(handler).ListModelsAsync(Connection());

        Assert.Equal(["maker/a:free", "maker/both", "maker/pictures"], models.Select(m => m.ModelId));
        Assert.Equal([AiModelBilling.Free, AiModelBilling.Unknown, AiModelBilling.Paid], models.Select(m => m.Billing));
    }

    [Theory]
    [InlineData(HttpStatusCode.NotFound, "No endpoints found matching your data policy (Free model publication)", AiProviderErrorKind.Configuration, "Who may handle your content")]
    [InlineData(HttpStatusCode.TooManyRequests, "Rate limit exceeded: free-models-per-day", AiProviderErrorKind.QuotaExceeded, "tomorrow")]
    public async Task Refusals_SayWhatToDo_AndAreNotRepeated(HttpStatusCode status, string message, AiProviderErrorKind kind, string says)
    {
        string body = JsonSerializer.Serialize(new { error = new { code = (int)status, message } });
        AiProviderException ex = await Assert.ThrowsAsync<AiProviderException>(() => Generate(new Handler(body, status)));
        Assert.Equal((kind, false), (ex.Error.Kind, ex.Error.Retryable));
        Assert.Contains(says, ex.Error.SanitizedMessage, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ABusyFreeModel_CanBeTriedAgain()
    {
        const string busy = """{"error":{"code":429,"message":"Rate limit exceeded: free-models-per-min"}}""";
        AiProviderException ex = await Assert.ThrowsAsync<AiProviderException>(() => Generate(new Handler(busy, HttpStatusCode.TooManyRequests)));
        Assert.Equal((AiProviderErrorKind.RateLimited, true), (ex.Error.Kind, ex.Error.Retryable));
    }

    private static OpenRouterContentStudioAiProvider Provider(Handler handler) => new(new ChatCompletionsTransport(handler));

    private static Task<AiStructuredGenerationResult> Generate(
        Handler handler, string? endpoint = null, Dictionary<string, string>? settings = null) =>
        Provider(handler).GenerateStructuredAsync(
            Connection(endpoint, settings),
            new AiStructuredGenerationRequest("c", "maker/a", "Write.", [new("brief", "one")], Schema, 900, TimeSpan.FromSeconds(5)));

    private static AiResolvedConnection Connection(string? endpoint = null, Dictionary<string, string>? settings = null) =>
        new("id", OpenRouterProviderConstants.ProviderId, endpoint, "maker/a", settings ?? [], null, new AiApiKeyCredential(Key));

    private sealed class Handler(Func<Uri, string> response, HttpStatusCode status = HttpStatusCode.OK) : HttpMessageHandler
    {
        public Handler(string response, HttpStatusCode status = HttpStatusCode.OK)
            : this(_ => response, status)
        {
        }

        public List<string> Uris { get; } = [];
        public List<string?> Bodies { get; } = [];
        public string? Authorization { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            string? body = request.Content is null ? null : await request.Content.ReadAsStringAsync(cancellationToken);
            Authorization = request.Headers.Authorization?.ToString();
            Uris.Add(request.RequestUri!.ToString());
            Bodies.Add(body);
            return new HttpResponseMessage(status)
            {
                Content = new StringContent(response(request.RequestUri), Encoding.UTF8, "application/json"),
            };
        }
    }
}
