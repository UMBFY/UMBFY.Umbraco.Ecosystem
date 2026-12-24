using System.Net;
using System.Text;
using System.Text.Json;
using UMBFY.Umbraco.ContentStudio.AI.Abstractions.Contracts;
using UMBFY.Umbraco.ContentStudio.AI.ChatCompletions;
using Xunit;

namespace UMBFY.Umbraco.ContentStudio.AI.OpenAICompatible.Tests;

public sealed class CompatibleProviderTests
{
    private const string Key = "secret-key-0123456789";
    private const string Schema = """{"type":"object","properties":{"title":{"type":"string"}},"required":["title"],"additionalProperties":false}""";

    [Theory]
    [InlineData("https://ai.example.com/v1", "https://ai.example.com/v1/chat/completions")]
    [InlineData("https://ai.example.com/v1/", "https://ai.example.com/v1/chat/completions")]
    [InlineData("https://ai.example.com/v1beta/openai", "https://ai.example.com/v1beta/openai/chat/completions")]
    [InlineData("http://localhost:11434/v1", "http://localhost:11434/v1/chat/completions")]
    public async Task Structured_KeepsTheServiceVersionPath(string endpoint, string expected)
    {
        var handler = new Handler(Answer("""{"title":"Hi"}"""));
        await Generate(handler, endpoint: endpoint);
        Assert.Equal(expected, handler.Uri!.ToString());
    }

    [Fact]
    public async Task SchemaMode_SendsStrictSchema_AndReturnsUsage()
    {
        var handler = new Handler(Answer("""{"title":"Hi"}"""));
        AiStructuredGenerationResult result = await Generate(handler);

        using JsonDocument body = JsonDocument.Parse(handler.Body!);
        JsonElement format = body.RootElement.GetProperty("response_format");
        Assert.Equal("json_schema", format.GetProperty("type").GetString());
        Assert.True(format.GetProperty("json_schema").GetProperty("strict").GetBoolean());
        Assert.Equal(900, body.RootElement.GetProperty("max_tokens").GetInt32());
        Assert.Equal(2, body.RootElement.GetProperty("messages").GetArrayLength());
        Assert.Equal("Bearer " + Key, handler.Authorization);
        Assert.Equal(12, result.Usage.InputTokens);
        Assert.Equal(5, result.Usage.OutputTokens);
    }

    [Theory]
    [InlineData("json_object", true)]
    [InlineData("prompt", false)]
    public async Task OtherModes_DescribeTheSchemaInThePrompt(string mode, bool sendsFormat)
    {
        var handler = new Handler(Answer("""{"title":"Hi"}"""));
        await Generate(handler, settings: new() { ["structuredOutput"] = mode });

        using JsonDocument body = JsonDocument.Parse(handler.Body!);
        Assert.Equal(sendsFormat, body.RootElement.TryGetProperty("response_format", out _));
        Assert.Contains("\"additionalProperties\":false", body.RootElement.GetProperty("messages")[0].GetProperty("content").GetString());
    }

    [Theory]
    [InlineData("```json\n{\"title\":\"Hi\"}\n```")]
    [InlineData("Here you go: {\"title\":\"Hi\"} Enjoy!")]
    [InlineData("<think>use {braces} here</think>{\"title\":\"Hi\"}")]
    public async Task Structured_FindsJsonInsideChattyAnswers(string content)
    {
        AiStructuredGenerationResult result = await Generate(new Handler(Answer(content)));
        Assert.Equal("""{"title":"Hi"}""", result.OutputJson);
    }

    [Theory]
    [InlineData("""{"title":"Hi""", "length")]
    [InlineData("I cannot do that as JSON", "stop")]
    public async Task UnusableAnswers_AreRetryable(string content, string finish)
    {
        AiProviderException ex = await Assert.ThrowsAsync<AiProviderException>(() => Generate(new Handler(Answer(content, finish))));
        Assert.True(ex.Error.Retryable);
    }

    [Theory]
    [InlineData(HttpStatusCode.Unauthorized, AiProviderErrorKind.Authentication, false)]
    [InlineData(HttpStatusCode.TooManyRequests, AiProviderErrorKind.RateLimited, true)]
    [InlineData(HttpStatusCode.BadGateway, AiProviderErrorKind.ProviderUnavailable, true)]
    [InlineData(HttpStatusCode.BadRequest, AiProviderErrorKind.InvalidRequest, false)]
    public async Task HttpErrors_AreMapped_AndNeverLeakTheKey(HttpStatusCode status, AiProviderErrorKind kind, bool retryable)
    {
        var handler = new Handler("{\"error\":{\"message\":\"bad key " + Key + "\"}}", status);
        AiProviderException ex = await Assert.ThrowsAsync<AiProviderException>(() => Generate(handler));
        Assert.Equal(kind, ex.Error.Kind);
        Assert.Equal(retryable, ex.Error.Retryable);
        Assert.DoesNotContain(Key, ex.ToString(), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("""{"error":{"message":"no credit","type":"insufficient_quota"}}""")]
    [InlineData("""[{"error":{"message":"no credit","code":"insufficient_quota"}}]""")]
    public async Task NoCreditLeft_IsNotRetried_AlthoughItIsAlsoStatus429(string body)
    {
        AiProviderException ex = await Assert.ThrowsAsync<AiProviderException>(
            () => Generate(new Handler(body, HttpStatusCode.TooManyRequests)));
        Assert.Equal(AiProviderErrorKind.QuotaExceeded, ex.Error.Kind);
        Assert.False(ex.Error.Retryable);
    }

    [Fact]
    public async Task MissingKey_IsRefused_UnlessTheEndpointIsTrustedLocal()
    {
        var handler = new Handler(Answer("""{"title":"Hi"}"""));
        await Assert.ThrowsAsync<AiProviderException>(() => Generate(handler, credential: new AiApiKeyCredential("")));
        Assert.Null(handler.Uri);

        await Generate(handler, "http://localhost:11434/v1", credential: new AiTrustedLocalEndpointCredential("http://localhost:11434/v1"));
        Assert.Null(handler.Authorization);
    }

    [Fact]
    public async Task Settings_ChangeTheKeyHeaderAndTokenParameter()
    {
        var handler = new Handler(Answer("""{"title":"Hi"}"""));
        await Generate(handler, settings: new() { ["apiKeyHeader"] = "api-key", ["tokenParameter"] = "max_completion_tokens" });
        Assert.Null(handler.Authorization);
        Assert.Equal(Key, handler.ApiKey);
        Assert.Contains("max_completion_tokens", handler.Body);
        Assert.DoesNotContain("\"max_tokens\"", handler.Body);
    }

    [Theory]
    [InlineData("""{"prompt":"0","completion":"0"}""", AiModelBilling.Free, null, null)]
    [InlineData("""{"prompt":"0","completion":"0","request":"0"}""", AiModelBilling.Free, null, null)]
    [InlineData("""{"prompt":"0.000000075","completion":"0.0000003"}""", AiModelBilling.Paid, "0.075", "0.3")]
    [InlineData("""{"prompt":0.000001,"completion":0}""", AiModelBilling.Paid, "1", "0")]
    [InlineData("""{"prompt":"0","completion":"0","request":"0.01"}""", AiModelBilling.Paid, null, null)]
    [InlineData("""{"prompt":"0","completion":"0","image_token":"0.00001","web_search":"0"}""", AiModelBilling.Paid, null, null)]
    [InlineData("""{"prompt":"0.000001","completion":"0.000007","image_output":"0.00003"}""", AiModelBilling.Paid, null, null)]
    [InlineData("""{"prompt":"0","completion":"0","web_search":"0.01"}""", AiModelBilling.Free, null, null)]
    [InlineData("""{"prompt":"-1","completion":"-1"}""", AiModelBilling.Unknown, null, null)]
    [InlineData("""{"prompt":3,"completion":15}""", AiModelBilling.Unknown, null, null)]
    [InlineData("""{"prompt":"0"}""", AiModelBilling.Unknown, null, null)]
    [InlineData("\"free\"", AiModelBilling.Unknown, null, null)]
    public async Task Models_AreFreeOrPaid_OnlyWhenTheServiceSaysSo(string pricing, AiModelBilling billing, string? input, string? output)
    {
        AiModelDescriptor model = Assert.Single(await Models("""{"data":[{"id":"a","pricing":PRICE}]}""".Replace("PRICE", pricing)));

        Assert.Equal(billing, model.Billing);
        Assert.Equal(input, model.Price?.InputPerMillion.ToString("0.######", System.Globalization.CultureInfo.InvariantCulture));
        Assert.Equal(output, model.Price?.OutputPerMillion.ToString("0.######", System.Globalization.CultureInfo.InvariantCulture));
    }

    [Theory]
    [InlineData("http://localhost:11434/v1", "small", AiModelBilling.OwnServer)]
    [InlineData("http://localhost:11434/v1", "large:cloud", AiModelBilling.Unknown)]
    [InlineData("https://ai.example.com/v1", "small", AiModelBilling.Unknown)]
    public async Task Models_WithoutAPrice_AreOnlyFreeOnTheOwnServer(string endpoint, string id, AiModelBilling billing) =>
        Assert.Equal(billing, Assert.Single(await Models("{\"data\":[{\"id\":\"" + id + "\"}]}", endpoint)).Billing);

    [Theory]
    [InlineData("a", "text", AiModelBilling.Free)]
    [InlineData("a", "image", AiModelBilling.Unknown)]
    [InlineData("a:free", "image", AiModelBilling.Free)]
    public async Task Models_WithoutTextAnswers_AreNotFreeJustBecauseTokensCostNothing(string id, string output, AiModelBilling billing) =>
        Assert.Equal(billing, Assert.Single(await Models(
            "{\"data\":[{\"id\":\"" + id + "\",\"pricing\":{\"prompt\":\"0\",\"completion\":\"0\"},\"architecture\":{\"output_modalities\":[\"" + output + "\"]}}]}")).Billing);

    [Theory]
    [InlineData("""{"error":{"code":429,"message":"Busy"}}""", AiProviderErrorKind.RateLimited, true)]
    [InlineData("""{"error":{"code":402,"message":"No credit"}}""", AiProviderErrorKind.QuotaExceeded, false)]
    [InlineData("""{"choices":[{"finish_reason":"error","error":{"code":502,"message":"Down"},"message":{"content":""}}]}""", AiProviderErrorKind.ProviderUnavailable, true)]
    public async Task AnErrorInsideASuccessfulAnswer_IsStillAnError(string answer, AiProviderErrorKind kind, bool retryable)
    {
        AiProviderException ex = await Assert.ThrowsAsync<AiProviderException>(() => Generate(new Handler(answer)));
        Assert.Equal((kind, retryable), (ex.Error.Kind, ex.Error.Retryable));
        Assert.Contains(ex.Error.SanitizedMessage, answer, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Models_TakeNameAndAbilitiesFromAGateway()
    {
        IReadOnlyList<AiModelDescriptor> models = await Models("""
            {"data":[
              {"id":"a","name":"Model A","architecture":{"output_modalities":["text"]},"supported_parameters":["structured_outputs","tools"]},
              {"id":"b","architecture":{"output_modalities":["image"]}},
              {"id":"c","architecture":{"output_modalities":["audio"]}},
              {"id":"d","name":5,"architecture":"?","supported_parameters":"?"}]}
            """);

        Assert.Equal("Model A", models[0].DisplayName);
        Assert.Equal(["a:text,structured", "b:image", "c:other", "d:"], models.Select(m => m.ModelId + ":" + string.Join(',', m.CapabilityTags)));
    }

    private static Task<IReadOnlyList<AiModelDescriptor>> Models(string answer, string endpoint = "https://ai.example.com/v1") =>
        new CompatibleContentStudioAiProvider(new ChatCompletionsTransport(new Handler(answer))).ListModelsAsync(Connection(endpoint));

    [Fact]
    public async Task ModelsAndConnectionTest_UseTheModelsRoute()
    {
        var handler = new Handler("""{"data":[{"id":"a"},{"name":"no-id"},{"id":"b"}]}""");
        var provider = new CompatibleContentStudioAiProvider(new ChatCompletionsTransport(handler));
        AiResolvedConnection connection = Connection("https://ai.example.com/v1");
        Assert.Equal(["a", "b"], (await provider.ListModelsAsync(connection)).Select(m => m.ModelId));
        Assert.True((await provider.TestConnectionAsync(connection)).Healthy);
        Assert.Equal("https://ai.example.com/v1/models", handler.Uri!.ToString());
    }

    [Theory]
    [InlineData(null, true)]
    [InlineData("service-default", false)]
    public async Task Image_IsAskedForAsData_AndReturned(string? format, bool asks)
    {
        var handler = new Handler("{\"data\":[{\"b64_json\":\"AQID\"}],\"usage\":{\"input_tokens\":7,\"output_tokens\":90}}");
        var settings = new Dictionary<string, string> { ["imageModel"] = " picture-model " };
        if (format is not null)
            settings["imageFormat"] = format;
        AiImageGenerationResult result = await GenerateImage(handler, settings);

        Assert.Equal([1, 2, 3], result.Content);
        Assert.Equal((7, 90), (result.Usage.InputTokens, result.Usage.OutputTokens));
        Assert.Equal("https://ai.example.com/v1/images/generations", handler.Uri!.ToString());
        Assert.True(handler.ImageCall);
        using JsonDocument body = JsonDocument.Parse(handler.Body!);
        Assert.Equal("picture-model", body.RootElement.GetProperty("model").GetString());
        Assert.Equal("A bicycle", body.RootElement.GetProperty("prompt").GetString());
        Assert.Equal(asks, body.RootElement.TryGetProperty("response_format", out _));
    }

    [Theory]
    [InlineData("{\"data\":[{\"url\":\"https://elsewhere.example/p.png\"}]}")]
    [InlineData("{\"data\":[{\"b64_json\":\"not base64!\"}]}")]
    [InlineData("{\"data\":[]}")]
    [InlineData("[]")]
    public async Task Image_WithoutUsableData_Fails_AndNoLinkIsFollowed(string answer)
    {
        var handler = new Handler(answer);
        AiProviderException ex = await Assert.ThrowsAsync<AiProviderException>(() => GenerateImage(handler, new() { ["imageModel"] = "m" }));
        Assert.False(ex.Error.Retryable);
        Assert.Equal("ai.example.com", handler.Uri!.Host);
    }

    [Fact]
    public async Task WithoutAnImageModel_NothingIsSent()
    {
        var handler = new Handler("{}");
        var provider = new CompatibleContentStudioAiProvider(new ChatCompletionsTransport(handler));
        Assert.False(provider.CanGenerateImages(new Dictionary<string, string>()));
        Assert.True(provider.CanGenerateImages(new Dictionary<string, string> { ["imageModel"] = "m" }));
        await Assert.ThrowsAsync<AiProviderException>(() => GenerateImage(handler, []));
        Assert.Null(handler.Uri);
    }

    private static Task<AiImageGenerationResult> GenerateImage(Handler handler, Dictionary<string, string> settings) =>
        new CompatibleContentStudioAiProvider(new ChatCompletionsTransport(handler)).GenerateImageAsync(
            Connection("https://ai.example.com/v1", settings),
            new AiImageGenerationRequest("c", "A bicycle", AiImageShape.Landscape, TimeSpan.FromSeconds(5)));

    private static Task<AiStructuredGenerationResult> Generate(
        Handler handler,
        string endpoint = "https://ai.example.com/v1",
        Dictionary<string, string>? settings = null,
        AiCredentialMaterial? credential = null) =>
        new CompatibleContentStudioAiProvider(new ChatCompletionsTransport(handler)).GenerateStructuredAsync(
            Connection(endpoint, settings, credential),
            new AiStructuredGenerationRequest(
                "c", "model-a", "Write.", [new("brief", "one"), new("brand", "two")], Schema, 900, TimeSpan.FromSeconds(5)));

    private static AiResolvedConnection Connection(
        string endpoint, Dictionary<string, string>? settings = null, AiCredentialMaterial? credential = null) =>
        new("id", CompatibleProviderConstants.ProviderId, endpoint, "model-a", settings ?? [], null, credential ?? new AiApiKeyCredential(Key));

    private static string Answer(string content, string finish = "stop") => JsonSerializer.Serialize(new
    {
        id = "r1",
        model = "model-a",
        choices = new[] { new { finish_reason = finish, message = new { role = "assistant", content } } },
        usage = new { prompt_tokens = 12, completion_tokens = 5 },
    });

    private sealed class Handler(string response, HttpStatusCode status = HttpStatusCode.OK) : HttpMessageHandler
    {
        public Uri? Uri { get; private set; }
        public string? Body { get; private set; }
        public string? Authorization { get; private set; }
        public string? ApiKey { get; private set; }
        public bool ImageCall { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Uri = request.RequestUri;
            ImageCall = request.Options.TryGetValue(AiImageResponse.IsImageCall, out bool image) && image;
            Authorization = request.Headers.Authorization?.ToString();
            ApiKey = request.Headers.TryGetValues("api-key", out IEnumerable<string>? values) ? values.Single() : null;
            Body = request.Content is null ? null : await request.Content.ReadAsStringAsync(cancellationToken);
            return new HttpResponseMessage(status) { Content = new StringContent(response, Encoding.UTF8, "application/json") };
        }
    }
}
