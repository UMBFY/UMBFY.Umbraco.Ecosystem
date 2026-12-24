using UMBFY.Umbraco.ContentStudio.Discovery.Models;
using UMBFY.Umbraco.ContentStudio.Health.Models;
using UMBFY.Umbraco.ContentStudio.Semantics;
using Xunit;

namespace UMBFY.Umbraco.ContentStudio.Tests;

public sealed class AiMappingPromptTests
{
    private static readonly PropertyCapability First = Field("overskrift", "Overskrift");
    private static readonly PropertyCapability Second = Field("teaser", "Teaser");

    [Fact]
    public void AnAnswer_CountsOnlyForAFieldThatWasOffered_AndForOneRole()
    {
        AiMappingType type = Type(1,
            new AiMappingGap(SemanticRole.PageHeading, [First, Second]),
            new AiMappingGap(SemanticRole.SupportingHeading, [First, Second]),
            new AiMappingGap(SemanticRole.SeoTitle, [Second]),
            new AiMappingGap(SemanticRole.CtaText, [First]));

        IReadOnlyList<AiMappingChoice> chosen = Assert.Single(AiMappingPrompt.Read(
            [type],
            $$"""{"t1":{"{{SemanticRole.PageHeading}}":"f1","{{SemanticRole.SupportingHeading}}":"f1","{{SemanticRole.SeoTitle}}":"f1","{{SemanticRole.CtaText}}":"","other":"f2"} }""")!);

        Assert.Equal((SemanticRole.PageHeading, "overskrift"), (Assert.Single(chosen).Role, chosen[0].PropertyAlias));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("no json")]
    [InlineData("[]")]
    public void AnAnswerThatIsNoObject_IsAskedAgain(string? output) =>
        Assert.Null(AiMappingPrompt.Read([Type(1, new AiMappingGap(SemanticRole.PageHeading, [First]))], output));

    [Fact]
    public void EveryRoleHasAMeaning_AndEverySchemaIsStrict()
    {
        AiMappingType type = Type(1, [.. SemanticRole.PropertyRoles.Select(r => new AiMappingGap(r, [First, Second]))]);

        string instructions = AiMappingPrompt.Instructions([type]);

        Assert.All(SemanticRole.PropertyRoles, r => Assert.Contains($"- {r}: ", instructions, StringComparison.Ordinal));
        Assert.Contains("\"t1\"", AiMappingPrompt.Schema([type]), StringComparison.Ordinal);
        Assert.Contains("Overskrift", Assert.Single(AiMappingPrompt.Segments([type])).Text, StringComparison.Ordinal);
    }

    [Fact]
    public void ALargeSite_IsAskedInParts_WithEveryTypeOnce()
    {
        AiMappingType[] types = [.. Enumerable.Range(1, 20).Select(i => Type(i, new AiMappingGap(SemanticRole.PageHeading, [First])))];

        IReadOnlyList<AiMappingType>[] calls = [.. AiMappingPrompt.Calls(types)];

        Assert.True(calls.Length > 1);
        Assert.Equal(types, calls.SelectMany(c => c));
    }

    private static PropertyCapability Field(string alias, string name) => new()
    {
        Key = Guid.NewGuid(), Alias = alias, Name = name, DataTypeKey = Guid.NewGuid(), PropertyEditorAlias = "Umbraco.TextBox",
        Kind = PropertyEditorKind.ShortText, Supported = true,
    };

    private static AiMappingType Type(int number, params AiMappingGap[] gaps) => new(
        new ContentTypeProfile { Key = Guid.NewGuid(), Alias = $"page{number}", Name = $"Page {number}", IsElement = false, Properties = [First, Second] },
        gaps,
        new Dictionary<string, string>());
}
