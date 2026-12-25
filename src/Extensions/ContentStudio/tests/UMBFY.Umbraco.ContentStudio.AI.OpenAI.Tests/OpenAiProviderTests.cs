using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.DependencyInjection;
using UMBFY.Umbraco.ContentStudio.AI.Abstractions;
using UMBFY.Umbraco.ContentStudio.AI.Abstractions.Contracts;
using UMBFY.Umbraco.ContentStudio.AI.Abstractions.Registration;
using UMBFY.Umbraco.ContentStudio.Discovery.Models;
using UMBFY.Umbraco.ContentStudio.Generation;
using UMBFY.Umbraco.ContentStudio.Health.Models;
using UMBFY.Umbraco.ContentStudio.PagePlanning;
using Xunit;

namespace UMBFY.Umbraco.ContentStudio.AI.OpenAI.Tests;

public sealed class OpenAiProviderTests
{
    private const string FakeKey = "sk-test-secret-key-abcdef0123456789";

    [Fact]
    public void Provider_HasStableIdentity_AndImplementedCapabilitiesOnly()
    {
        OpenAiContentStudioAiProvider provider = OpenAiContentStudioAiProvider.CreateForTests(new StubHandler(_ => okModels()));
        AiProviderDescriptor descriptor = provider.GetDescriptor();

        Assert.Equal(OpenAiProviderConstants.ProviderId, provider.ProviderId);
        Assert.Equal(ContentStudioAiContractVersions.Current, provider.ContractVersion);
        Assert.Equal(OpenAiProviderConstants.ProviderId, descriptor.ProviderId);
        Assert.Contains(AiAuthenticationMode.ApiKeyHeader, descriptor.AuthenticationModes);
        Assert.Contains(AiAuthenticationMode.BearerToken, descriptor.AuthenticationModes);
        // Dual-auth discovery: OAuth is declared on the descriptor; Settings DTO keeps it non-operational until policy.
        Assert.Contains(AiAuthenticationMode.OAuthAuthorizationCodePkce, descriptor.AuthenticationModes);
        Assert.True(descriptor.Capabilities.OAuthAuthorizationCodePkce);
        Assert.True(descriptor.Capabilities.TextGeneration);
        Assert.True(descriptor.Capabilities.StructuredOutput);
        Assert.Equal(AiStructuredOutputMode.NativeJsonSchema, descriptor.Capabilities.StructuredOutputMode);
        Assert.True(descriptor.Capabilities.ModelListing);
        Assert.True(descriptor.Capabilities.ConnectionTesting);
        Assert.True(descriptor.Capabilities.UsageReporting);
        Assert.False(descriptor.Capabilities.CostEstimation);
        Assert.Contains(descriptor.ConfigurationFields, f => f.FieldId == OpenAiProviderConstants.ApiKeyFieldId && f.Kind == AiConfigurationFieldKind.Password);
        Assert.DoesNotContain(FakeKey, descriptor.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void Composer_RegistersProvider_ViaAbstractionsExtension()
    {
        var services = new ServiceCollection();
        services.AddContentStudioAiProvider<OpenAiContentStudioAiProvider>();
        services.AddHttpClient();
        ServiceProvider sp = services.BuildServiceProvider();

        IContentStudioAiProvider provider = Assert.Single(sp.GetRequiredService<IEnumerable<IContentStudioAiProvider>>());
        Assert.Equal(OpenAiProviderConstants.ProviderId, provider.ProviderId);
        Assert.IsType<OpenAiContentStudioAiProvider>(provider);
        Assert.IsAssignableFrom<IAiConnectionTester>(provider);
        Assert.IsAssignableFrom<IAiModelCatalog>(provider);
        Assert.IsAssignableFrom<IAiTextGenerator>(provider);
        Assert.IsAssignableFrom<IAiStructuredGenerator>(provider);
    }

    [Fact]
    public async Task ConnectionTest_Succeeds_OnModelsList()
    {
        var handler = new RecordingHandler(_ => okModels());
        OpenAiContentStudioAiProvider provider = OpenAiContentStudioAiProvider.CreateForTests(handler);
        AiProviderHealthResult health = await provider.TestConnectionAsync(Connection(), CancellationToken.None);

        Assert.True(health.Healthy);
        Assert.Equal(HttpMethod.Get, handler.LastMethod);
        Assert.Equal("https://api.openai.com/v1/models", handler.LastUri!.ToString());
        Assert.Equal("Bearer", handler.LastAuthScheme);
        Assert.Equal(FakeKey, handler.LastAuthParameter);
        Assert.DoesNotContain("generate", handler.LastUri.AbsolutePath, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Image_UsesTheImageModel_AndNeverFollowsALink()
    {
        string? sent = null;
        string answer = "{\"data\":[{\"b64_json\":\"AQID\"}],\"usage\":{\"input_tokens\":7,\"output_tokens\":90}}";
        OpenAiContentStudioAiProvider provider = OpenAiContentStudioAiProvider.CreateForTests(new CaptureBodyHandler(body =>
        {
            sent = body;
            return Json(HttpStatusCode.OK, answer);
        }));
        var request = new AiImageGenerationRequest("c", "A bicycle", AiImageShape.Portrait, TimeSpan.FromSeconds(5));
        await Assert.ThrowsAsync<OpenAiProviderException>(() => provider.GenerateImageAsync(Connection(), request));
        Assert.Null(sent);

        AiResolvedConnection connection = Connection() with { Settings = new Dictionary<string, string> { ["imageModel"] = "picture-model" } };
        AiImageGenerationResult result = await provider.GenerateImageAsync(connection, request);
        Assert.Equal([1, 2, 3], result.Content);
        Assert.Equal(90, result.Usage.OutputTokens);
        using JsonDocument payload = JsonDocument.Parse(sent!);
        Assert.Equal("picture-model", payload.RootElement.GetProperty("model").GetString());
        Assert.Equal("1024x1536", payload.RootElement.GetProperty("size").GetString());

        answer = "{\"data\":[{\"url\":\"https://elsewhere.example/p.png\"}]}";
        await Assert.ThrowsAsync<OpenAiProviderException>(() => provider.GenerateImageAsync(connection, request));
    }

    [Fact]
    public async Task ConnectionTest_MapsUnauthorized()
    {
        OpenAiContentStudioAiProvider provider = OpenAiContentStudioAiProvider.CreateForTests(
            new StubHandler(_ => Json(HttpStatusCode.Unauthorized, """{"error":{"message":"Incorrect API key sk-test-secret-key-abcdef0123456789"}}""")));
        AiProviderHealthResult health = await provider.TestConnectionAsync(Connection(), CancellationToken.None);

        Assert.False(health.Healthy);
        Assert.Equal(AiProviderErrorKind.Authentication, health.ErrorKind);
        Assert.DoesNotContain(FakeKey, health.Message ?? string.Empty, StringComparison.Ordinal);
        Assert.Contains("[redacted]", health.Message ?? string.Empty, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ConnectionTest_MapsForbidden_AndRateLimit_WithRetryAfter()
    {
        OpenAiContentStudioAiProvider forbidden = OpenAiContentStudioAiProvider.CreateForTests(
            new StubHandler(_ => Json(HttpStatusCode.Forbidden, """{"error":{"message":"no access"}}""")));
        AiProviderHealthResult denied = await forbidden.TestConnectionAsync(Connection(), CancellationToken.None);
        Assert.Equal(AiProviderErrorKind.Authorization, denied.ErrorKind);

        var rateHandler = new StubHandler(_ =>
        {
            var response = Json(HttpStatusCode.TooManyRequests, """{"error":{"message":"rate"}}""");
            response.Headers.RetryAfter = new RetryConditionHeaderValue(TimeSpan.FromSeconds(12));
            return response;
        });
        OpenAiContentStudioAiProvider rateLimited = OpenAiContentStudioAiProvider.CreateForTests(rateHandler);
        var ex = await Assert.ThrowsAsync<OpenAiProviderException>(
            () => rateLimited.ListModelsAsync(Connection(), CancellationToken.None));
        Assert.Equal(AiProviderErrorKind.RateLimited, ex.Error.Kind);
        Assert.True(ex.Error.Retryable);
        Assert.Equal(TimeSpan.FromSeconds(12), ex.Error.RetryAfter);
    }

    [Theory]
    [InlineData("insufficient_quota", "credit_balance_exhausted")]
    [InlineData("insufficient_quota", null)]
    [InlineData(null, "billing_hard_limit_reached")]
    public async Task NoCreditLeft_IsNotRetried_AlthoughItIsAlsoStatus429(string? type, string? code)
    {
        string body = System.Text.Json.JsonSerializer.Serialize(new { error = new { message = "You have no credits remaining.", type, code } });
        OpenAiContentStudioAiProvider provider = OpenAiContentStudioAiProvider.CreateForTests(
            new StubHandler(_ => Json(HttpStatusCode.TooManyRequests, body)));

        var ex = await Assert.ThrowsAsync<OpenAiProviderException>(() => provider.ListModelsAsync(Connection(), CancellationToken.None));

        Assert.Equal(AiProviderErrorKind.QuotaExceeded, ex.Error.Kind);
        Assert.False(ex.Error.Retryable);
        Assert.Equal("You have no credits remaining.", ex.Error.SanitizedMessage);
    }

    [Fact]
    public async Task ListModels_ReturnsStableIds_WithoutFabricatingUnknownCapabilities()
    {
        OpenAiContentStudioAiProvider provider = OpenAiContentStudioAiProvider.CreateForTests(new StubHandler(_ =>
            Json(HttpStatusCode.OK, """
            {"data":[
              {"id":"gpt-4o-mini"},
              {"id":"custom-finetune-xyz"},
              {"id":"gpt-3.5-turbo"}
            ]}
            """)));

        IReadOnlyList<AiModelDescriptor> models = await provider.ListModelsAsync(Connection(), CancellationToken.None);
        Assert.Equal(3, models.Count);
        Assert.Equal("gpt-4o-mini", models[0].ModelId);
        Assert.Contains("structured", models[0].CapabilityTags);
        Assert.Empty(models[1].CapabilityTags);
        Assert.Contains("text", models[2].CapabilityTags);
        Assert.DoesNotContain(models[1].CapabilityTags, t => t.Equals("vision", StringComparison.OrdinalIgnoreCase));
    }

    [Theory]
    [InlineData("maker-image-2", "image")]
    [InlineData("maker-mini-tts", "other")]
    [InlineData("maker-transcribe", "other")]
    [InlineData("maker-realtime-mini", "other")]
    [InlineData("maker-embedding-small", "other")]
    [InlineData("maker-moderation-latest", "other")]
    [InlineData("maker-unknown", "")]
    public async Task ListModels_SaysWhatAModelIsFor_AndThatItIsPaid(string id, string tags)
    {
        OpenAiContentStudioAiProvider provider = OpenAiContentStudioAiProvider.CreateForTests(new StubHandler(_ =>
            Json(HttpStatusCode.OK, "{\"data\":[{\"id\":\"" + id + "\"}]}")));

        AiModelDescriptor model = Assert.Single(await provider.ListModelsAsync(Connection(), CancellationToken.None));

        Assert.Equal(tags, string.Join(',', model.CapabilityTags));
        Assert.Equal(AiModelBilling.Paid, model.Billing);
        Assert.Null(model.Price);
    }

    [Fact]
    public async Task GenerateText_MapsUsage_AndRejectsIncomplete()
    {
        OpenAiContentStudioAiProvider ok = OpenAiContentStudioAiProvider.CreateForTests(new StubHandler(_ =>
            Json(HttpStatusCode.OK, """
            {
              "id":"resp_1",
              "status":"completed",
              "model":"gpt-4o-mini",
              "output_text":"Hello world",
              "usage":{"input_tokens":11,"output_tokens":2}
            }
            """)));

        AiTextGenerationResult result = await ok.GenerateTextAsync(
            Connection(model: "gpt-4o-mini"),
            TextRequest("gpt-4o-mini"),
            CancellationToken.None);

        Assert.Equal("Hello world", result.Text);
        Assert.Equal("completed", result.FinishReason);
        Assert.Equal(11, result.Usage.InputTokens);
        Assert.Equal(2, result.Usage.OutputTokens);
        Assert.False(result.Usage.Estimated);

        OpenAiContentStudioAiProvider incomplete = OpenAiContentStudioAiProvider.CreateForTests(new StubHandler(_ =>
            Json(HttpStatusCode.OK, """{"id":"resp_2","status":"incomplete","output_text":"","model":"gpt-4o-mini"}""")));
        var ex = await Assert.ThrowsAsync<OpenAiProviderException>(
            () => incomplete.GenerateTextAsync(Connection(model: "gpt-4o-mini"), TextRequest("gpt-4o-mini"), CancellationToken.None));
        Assert.Equal(AiProviderErrorKind.InvalidRequest, ex.Error.Kind);
    }

    [Fact]
    public async Task GenerateStructured_AcceptsValidJson_RejectsInvalid_AndRefusals()
    {
        OpenAiContentStudioAiProvider valid = OpenAiContentStudioAiProvider.CreateForTests(new StubHandler(_ =>
            Json(HttpStatusCode.OK, """
            {
              "id":"resp_s",
              "status":"completed",
              "model":"gpt-4o-mini",
              "output_text":"{\"title\":\"A\"}",
              "usage":{"input_tokens":5,"output_tokens":3}
            }
            """)));

        AiStructuredGenerationResult structured = await valid.GenerateStructuredAsync(
            Connection(model: "gpt-4o-mini"),
            StructuredRequest("gpt-4o-mini", """{"type":"object","properties":{"title":{"type":"string"}},"required":["title"]}"""),
            CancellationToken.None);
        Assert.Equal("""{"title":"A"}""", structured.OutputJson);

        OpenAiContentStudioAiProvider invalidJson = OpenAiContentStudioAiProvider.CreateForTests(new StubHandler(_ =>
            Json(HttpStatusCode.OK, """{"status":"completed","model":"gpt-4o-mini","output_text":"not-json"}""")));
        var bad = await Assert.ThrowsAsync<OpenAiProviderException>(
            () => invalidJson.GenerateStructuredAsync(
                Connection(model: "gpt-4o-mini"),
                StructuredRequest("gpt-4o-mini", """{"type":"object"}"""),
                CancellationToken.None));
        Assert.Equal(AiProviderErrorKind.Protocol, bad.Error.Kind);

        OpenAiContentStudioAiProvider refused = OpenAiContentStudioAiProvider.CreateForTests(new StubHandler(_ =>
            Json(HttpStatusCode.OK, """
            {
              "status":"completed",
              "model":"gpt-4o-mini",
              "output":[{"content":[{"type":"refusal","refusal":"I cannot help with that."}]}]
            }
            """)));
        var refusal = await Assert.ThrowsAsync<OpenAiProviderException>(
            () => refused.GenerateStructuredAsync(
                Connection(model: "gpt-4o-mini"),
                StructuredRequest("gpt-4o-mini", """{"type":"object"}"""),
                CancellationToken.None));
        Assert.Equal(AiProviderErrorKind.ContentFiltered, refusal.Error.Kind);
    }

    [Fact]
    public async Task GenerateStructured_RejectsInvalidSchemaInput()
    {
        OpenAiContentStudioAiProvider provider = OpenAiContentStudioAiProvider.CreateForTests(new StubHandler(_ => okModels()));
        var ex = await Assert.ThrowsAsync<OpenAiProviderException>(
            () => provider.GenerateStructuredAsync(
                Connection(model: "gpt-4o-mini"),
                StructuredRequest("gpt-4o-mini", "{not-json"),
                CancellationToken.None));
        Assert.Equal(AiProviderErrorKind.Configuration, ex.Error.Kind);
        Assert.False(ex.Error.Retryable);
        Assert.IsAssignableFrom<AiProviderException>(ex);
    }

    [Fact]
    public async Task GenerateStructured_SerializesBusinessAwareSchema_WithEvidenceRequired()
    {
        // Exercise the real GenerationJsonSchemaBuilder payload (not a hand-written schema) through the OpenAI adapter.
        GenerationPlan plan = new()
        {
            ContentKey = Guid.NewGuid(),
            ContentTypeKey = Guid.NewGuid(),
            ContentTypeAlias = "umbfySvcHome",
            Culture = "en",
            ContentVersionId = "1",
            SchemaFingerprint = "fp",
            MappingRevision = 1,
            Items =
            [
                new GenerationPlanItem
                {
                    Role = SemanticRole.SeoTitle,
                    PropertyTypeKey = Guid.NewGuid(),
                    PropertyAlias = "seoTitle",
                    EditorKind = PropertyEditorKind.ShortText,
                    PropertyEditorAlias = "Umbraco.TextBox",
                    BindingFingerprint = "fp",
                    Mandatory = true,
                    MaxChars = 70,
                    CurrentValue = "before",
                },
            ],
            Unsupported = [],
        };
        string schema = GenerationJsonSchemaBuilder.Build(plan, businessAware: true);
        JsonObject schemaRoot = JsonNode.Parse(schema)!.AsObject();
        var required = schemaRoot["required"]!.AsArray().Select(n => n!.GetValue<string>()).ToArray();
        Assert.Contains(SemanticRole.SeoTitle, required);
        Assert.Contains("evidenceItemIds", required);

        string? requestBody = null;
        var capture = new CaptureBodyHandler(body =>
        {
            requestBody = body;
            return Json(HttpStatusCode.OK, """
                {
                  "id":"resp_schema",
                  "status":"completed",
                  "model":"gpt-4o-mini",
                  "output_text":"{\"seoTitle\":\"A\",\"evidenceItemIds\":[]}",
                  "usage":{"input_tokens":5,"output_tokens":3}
                }
                """);
        });

        OpenAiContentStudioAiProvider provider = OpenAiContentStudioAiProvider.CreateForTests(capture);
        AiStructuredGenerationResult result = await provider.GenerateStructuredAsync(
            Connection(model: "gpt-4o-mini"),
            StructuredRequest("gpt-4o-mini", schema),
            CancellationToken.None);

        Assert.Contains("seoTitle", result.OutputJson, StringComparison.Ordinal);
        Assert.False(string.IsNullOrWhiteSpace(requestBody));
        string compact = requestBody!.Replace(" ", string.Empty).Replace("\n", string.Empty).Replace("\r", string.Empty);
        Assert.Contains("\"type\":\"json_schema\"", compact, StringComparison.Ordinal);
        Assert.Contains("\"strict\":true", compact, StringComparison.Ordinal);
        Assert.Contains("\"name\":\"content_studio_schema\"", compact, StringComparison.Ordinal);
        Assert.Contains("\"evidenceItemIds\"", compact, StringComparison.Ordinal);
        Assert.Contains($"\"required\":[\"{SemanticRole.SeoTitle}\",\"evidenceItemIds\"]", compact, StringComparison.Ordinal);
        Assert.Contains("\"additionalProperties\":false", compact, StringComparison.Ordinal);

        // Confirm the adapter transmitted the builder schema object (parse/re-serialize may reorder keys).
        JsonObject requestRoot = JsonNode.Parse(requestBody)!.AsObject();
        JsonNode transmitted = requestRoot["text"]!["format"]!["schema"]
            ?? throw new Xunit.Sdk.XunitException("Outgoing OpenAI payload missing text.format.schema.");
        Assert.True(JsonNode.DeepEquals(schemaRoot, transmitted));
    }

    [Fact]
    public async Task GenerateStructured_MapsInvalidSchemaHttp_AsNonRetryableConfiguration()
    {
        OpenAiContentStudioAiProvider provider = OpenAiContentStudioAiProvider.CreateForTests(new StubHandler(_ =>
            Json(HttpStatusCode.BadRequest, """
            {"error":{"message":"Invalid schema for response_format 'content_studio_schema': In context=(), 'required' is required to be supplied and to be an array including every key in properties. Missing 'evidenceItemIds'."}}
            """)));

        var ex = await Assert.ThrowsAsync<OpenAiProviderException>(
            () => provider.GenerateStructuredAsync(
                Connection(model: "gpt-4o-mini"),
                StructuredRequest("gpt-4o-mini", """{"type":"object","additionalProperties":false,"properties":{"seoTitle":{"type":"string"}},"required":["seoTitle"]}"""),
                CancellationToken.None));

        Assert.Equal(AiProviderErrorKind.Configuration, ex.Error.Kind);
        Assert.False(ex.Error.Retryable);
        Assert.Contains("Invalid schema", ex.Error.SanitizedMessage, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(FakeKey, ex.Error.SanitizedMessage, StringComparison.Ordinal);
    }

    [Fact]
    public void ErrorMapper_ClassifiesStrictSchemaRejection()
    {
        Assert.True(OpenAiErrorMapper.IsStrictSchemaRejection(
            "Invalid schema for response_format 'content_studio_schema': 'required' is required to be supplied"));
        AiProviderError error = OpenAiErrorMapper.FromHttp(
            HttpStatusCode.BadRequest,
            """{"error":{"message":"Invalid schema for response_format 'content_studio_schema': Missing 'evidenceItemIds'."}}""",
            FakeKey);
        Assert.Equal(AiProviderErrorKind.Configuration, error.Kind);
        Assert.False(error.Retryable);
    }

    [Fact]
    public async Task GenerateStructured_RejectsUnsupportedOpenAiKeywords_BeforeHttp()
    {
        OpenAiContentStudioAiProvider provider = OpenAiContentStudioAiProvider.CreateForTests(new StubHandler(_ =>
            throw new InvalidOperationException("HTTP must not be reached for unsupported schema keywords.")));

        var ex = await Assert.ThrowsAsync<OpenAiProviderException>(
            () => provider.GenerateStructuredAsync(
                Connection(model: "gpt-4o-mini"),
                StructuredRequest("gpt-4o-mini", """{"type":"object","additionalProperties":false,"properties":{"title":{"type":"string"}},"required":["title"],"oneOf":[{"type":"object"}]}"""),
                CancellationToken.None));

        Assert.Equal(AiProviderErrorKind.Configuration, ex.Error.Kind);
        Assert.False(ex.Error.Retryable);
        Assert.Contains("oneOf", ex.Error.SanitizedMessage, StringComparison.Ordinal);
    }

    [Fact]
    public async Task GenerateStructured_SerializesPagePlanSchema_ThroughOpenAiAdapter()
    {
        string schema = PagePlanJsonSchemaBuilder.Build();
        JsonObject schemaRoot = JsonNode.Parse(schema)!.AsObject();
        Assert.Contains("sections", schemaRoot["required"]!.AsArray().Select(n => n!.GetValue<string>()));

        string? requestBody = null;
        var capture = new CaptureBodyHandler(body =>
        {
            requestBody = body;
            return Json(HttpStatusCode.OK, """
                {
                  "id":"resp_page_plan",
                  "status":"completed",
                  "model":"gpt-4o-mini",
                  "output_text":"{\"pageObjective\":\"Services\",\"seoIntent\":\"\",\"sections\":[{\"clientTempId\":\"s1\",\"sortOrder\":0,\"purpose\":\"Hero\",\"contentElementTypeKey\":\"55555555-5555-5555-5555-555555555555\",\"targetPropertyTypeKey\":\"\",\"targetDataTypeKey\":\"\",\"placementKind\":\"root\",\"areaKey\":\"\",\"parentClientTempId\":\"\",\"columnSpan\":0,\"rowSpan\":0,\"settingsElementTypeKey\":\"\",\"action\":\"propose-new\",\"selectionRationale\":\"\",\"requiredSettings\":[],\"requiredReferences\":[],\"unresolvedRequirements\":[]}],\"unresolvedRequirements\":[]}",
                  "usage":{"input_tokens":8,"output_tokens":12}
                }
                """);
        });

        OpenAiContentStudioAiProvider provider = OpenAiContentStudioAiProvider.CreateForTests(capture);
        AiStructuredGenerationResult result = await provider.GenerateStructuredAsync(
            Connection(model: "gpt-4o-mini"),
            StructuredRequest("gpt-4o-mini", schema),
            CancellationToken.None);

        Assert.Contains("pageObjective", result.OutputJson, StringComparison.Ordinal);
        Assert.Contains("sections", result.OutputJson, StringComparison.Ordinal);
        Assert.False(string.IsNullOrWhiteSpace(requestBody));
        JsonObject requestRoot = JsonNode.Parse(requestBody!)!.AsObject();
        JsonNode transmitted = requestRoot["text"]!["format"]!["schema"]
            ?? throw new Xunit.Sdk.XunitException("Outgoing OpenAI payload missing text.format.schema.");
        Assert.True(JsonNode.DeepEquals(schemaRoot, transmitted));
        Assert.Contains("\"strict\":true", requestBody!.Replace(" ", string.Empty), StringComparison.Ordinal);
    }

    [Fact]
    public async Task EndpointGuard_RejectsNonOfficialHosts()
    {
        OpenAiContentStudioAiProvider provider = OpenAiContentStudioAiProvider.CreateForTests(new StubHandler(_ => okModels()));
        var connection = new AiResolvedConnection(
            "c1",
            OpenAiProviderConstants.ProviderId,
            "https://evil.example/v1/",
            "gpt-4o-mini",
            new Dictionary<string, string>(),
            FakeKey,
            new AiApiKeyCredential(FakeKey));

        AiProviderHealthResult health = await provider.TestConnectionAsync(connection, CancellationToken.None);
        Assert.False(health.Healthy);
        Assert.Equal(AiProviderErrorKind.Configuration, health.ErrorKind);
    }

    [Fact]
    public async Task Transport_RejectsOversizedPayloads()
    {
        OpenAiContentStudioAiProvider provider = OpenAiContentStudioAiProvider.CreateForTests(new StubHandler(_ =>
        {
            string body = new string('x', OpenAiProviderConstants.MaxResponseBytes + 10);
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(body, Encoding.UTF8, "application/json"),
            };
        }));

        var ex = await Assert.ThrowsAsync<OpenAiProviderException>(
            () => provider.ListModelsAsync(Connection(), CancellationToken.None));
        Assert.Equal(AiProviderErrorKind.Protocol, ex.Error.Kind);
        Assert.Contains("maximum allowed size", ex.Error.SanitizedMessage, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Cancellation_IsHonoured()
    {
        var cts = new CancellationTokenSource();
        await cts.CancelAsync();
        OpenAiContentStudioAiProvider provider = OpenAiContentStudioAiProvider.CreateForTests(
            new StubHandler(_ => throw new OperationCanceledException(cts.Token)));

        AiProviderHealthResult health = await provider.TestConnectionAsync(Connection(), cts.Token);
        Assert.False(health.Healthy);
        Assert.Equal(AiProviderErrorKind.Cancelled, health.ErrorKind);
    }

    [Fact]
    public async Task ServerFailure_AndMalformedResponses_AreNormalized()
    {
        OpenAiContentStudioAiProvider serverError = OpenAiContentStudioAiProvider.CreateForTests(
            new StubHandler(_ => Json(HttpStatusCode.InternalServerError, """{"error":{"message":"boom"}}""")));
        var unavailable = await Assert.ThrowsAsync<OpenAiProviderException>(
            () => serverError.ListModelsAsync(Connection(), CancellationToken.None));
        Assert.Equal(AiProviderErrorKind.ProviderUnavailable, unavailable.Error.Kind);
        Assert.True(unavailable.Error.Retryable);

        OpenAiContentStudioAiProvider malformed = OpenAiContentStudioAiProvider.CreateForTests(
            new StubHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("not-json", Encoding.UTF8, "application/json"),
            }));
        var protocol = await Assert.ThrowsAsync<OpenAiProviderException>(
            () => malformed.ListModelsAsync(Connection(), CancellationToken.None));
        Assert.Equal(AiProviderErrorKind.Protocol, protocol.Error.Kind);
    }

    [Fact]
    public async Task OptionalOrganizationAndProjectHeaders_AreForwarded()
    {
        var handler = new RecordingHandler(_ => okModels());
        OpenAiContentStudioAiProvider provider = OpenAiContentStudioAiProvider.CreateForTests(handler);
        var connection = new AiResolvedConnection(
            "c1",
            OpenAiProviderConstants.ProviderId,
            OpenAiProviderConstants.OfficialBaseUrl,
            null,
            new Dictionary<string, string>
            {
                [OpenAiProviderConstants.OrganizationFieldId] = "org_123",
                [OpenAiProviderConstants.ProjectFieldId] = "proj_456",
            },
            null,
            new AiApiKeyCredential(FakeKey));

        await provider.TestConnectionAsync(connection, CancellationToken.None);
        Assert.Equal("org_123", handler.LastOrganization);
        Assert.Equal("proj_456", handler.LastProject);
    }

    [Fact]
    public void ResolvedConnection_ToString_DoesNotLeakSecrets()
    {
        AiResolvedConnection connection = Connection();
        string text = connection.ToString();
        Assert.DoesNotContain(FakeKey, text, StringComparison.Ordinal);
        Assert.Contains("redacted", text, StringComparison.OrdinalIgnoreCase);
        Assert.Equal("AiApiKeyCredential(redacted)", connection.CredentialMaterial!.ToString());
    }

    private static AiResolvedConnection Connection(string? model = null) =>
        new(
            "conn-1",
            OpenAiProviderConstants.ProviderId,
            OpenAiProviderConstants.OfficialBaseUrl,
            model,
            new Dictionary<string, string>(),
            FakeKey,
            new AiApiKeyCredential(FakeKey));

    private static AiTextGenerationRequest TextRequest(string model) =>
        new("corr-1", model, "Be brief.", [new AiUntrustedSegment("fixture", "hello")], 64, TimeSpan.FromSeconds(30));

    private static AiStructuredGenerationRequest StructuredRequest(string model, string schema) =>
        new("corr-2", model, "Return JSON.", [new AiUntrustedSegment("fixture", "hello")], schema, 64, TimeSpan.FromSeconds(30));

    private static HttpResponseMessage okModels() =>
        Json(HttpStatusCode.OK, """{"data":[{"id":"gpt-4o-mini"}]}""");

    private static HttpResponseMessage Json(HttpStatusCode status, string body) =>
        new(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") };

    private sealed class StubHandler : HttpMessageHandler
    {
        private readonly Func<HttpRequestMessage, HttpResponseMessage> _responder;

        public StubHandler(Func<HttpRequestMessage, HttpResponseMessage> responder) => _responder = responder;

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(_responder(request));
        }
    }

    private sealed class RecordingHandler : HttpMessageHandler
    {
        private readonly Func<HttpRequestMessage, HttpResponseMessage> _responder;

        public RecordingHandler(Func<HttpRequestMessage, HttpResponseMessage> responder) => _responder = responder;

        public HttpMethod? LastMethod { get; private set; }
        public Uri? LastUri { get; private set; }
        public string? LastAuthScheme { get; private set; }
        public string? LastAuthParameter { get; private set; }
        public string? LastOrganization { get; private set; }
        public string? LastProject { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            LastMethod = request.Method;
            LastUri = request.RequestUri;
            LastAuthScheme = request.Headers.Authorization?.Scheme;
            LastAuthParameter = request.Headers.Authorization?.Parameter;
            if (request.Headers.TryGetValues("OpenAI-Organization", out IEnumerable<string>? org))
                LastOrganization = org.FirstOrDefault();
            if (request.Headers.TryGetValues("OpenAI-Project", out IEnumerable<string>? project))
                LastProject = project.FirstOrDefault();
            return Task.FromResult(_responder(request));
        }
    }

    private sealed class CaptureBodyHandler : HttpMessageHandler
    {
        private readonly Func<string?, HttpResponseMessage> _responder;

        public CaptureBodyHandler(Func<string?, HttpResponseMessage> responder) => _responder = responder;

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            string? body = request.Content is null
                ? null
                : await request.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
            return _responder(body);
        }
    }
}
