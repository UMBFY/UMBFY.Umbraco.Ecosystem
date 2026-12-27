using System.Text.Json.Nodes;
using UMBFY.Umbraco.EnvironmentManager.Mutations;
using Xunit;

namespace UMBFY.Umbraco.EnvironmentManager.Tests.Snapshots;

public sealed class SchemaPayloadTests
{
    [Fact]
    public void KeepSecrets_TakesTheValueOfThisSite()
    {
        JsonObject result = DataTypePayload.KeepSecrets(
            Json("""{"apiKey":"[REDACTED]","max":3,"nested":{"secret":"[REDACTED]"}}"""),
            Json("""{"apiKey":"here","max":1,"nested":{"secret":"too"}}"""),
            "[REDACTED]");

        Assert.Equal("""{"apiKey":"here","max":3,"nested":{"secret":"too"}}""", result.ToJsonString());
    }

    [Fact]
    public void KeepSecrets_WithoutAValueHere_LeavesItOut() =>
        Assert.Equal("""{"max":3}""", DataTypePayload.KeepSecrets(Json("""{"apiKey":"[REDACTED]","max":3}"""), null, "[REDACTED]").ToJsonString());

    [Fact]
    public void ContentType_OfAnOlderSnapshot_DoesNotSayWhatItAllows() =>
        Assert.Null(ContentTypePayload.Parse("""{"alias":"article","propertyGroups":[]}""").AllowedContentTypes);

    private static JsonObject Json(string text) => (JsonObject)JsonNode.Parse(text)!;
}
