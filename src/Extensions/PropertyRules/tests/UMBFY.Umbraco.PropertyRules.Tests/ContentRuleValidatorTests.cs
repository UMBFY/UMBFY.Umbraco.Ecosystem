using System.Text.Json;
using UMBFY.Umbraco.PropertyRules.Configuration;
using UMBFY.Umbraco.PropertyRules.Domain.Actions;
using UMBFY.Umbraco.PropertyRules.Domain.Conditions;
using UMBFY.Umbraco.PropertyRules.Domain.Operators;
using UMBFY.Umbraco.PropertyRules.Domain.Rules;
using UMBFY.Umbraco.PropertyRules.Domain.Schema;
using UMBFY.Umbraco.PropertyRules.Validation;
using Umbraco.Cms.Core.Models;
using Xunit;

namespace UMBFY.Umbraco.PropertyRules.Tests;

/// <summary>
/// Publish-time enforcement, against the specification's Journey Card scenario and the
/// block, culture and exposure cases that only show up on a real document.
/// <para>
/// These are the tests that would have caught two defects found by running the package:
/// a conditionally required Multi URL Picker passing with nothing chosen (because
/// <c>"[]"</c> is a non-blank string), and a requirement being raised against a block the
/// culture being published does not have.
/// </para>
/// </summary>
public sealed class ContentRuleValidatorTests
{
    private const string CardsAlias = "cards";

    private static readonly Guid JourneyCard = TestSchema.Key("journeyCard");
    private static readonly Guid Page = TestSchema.Key("page");

    // ---------------------------------------------------------------- Journey Card, flat

    [Fact]
    public async Task DisplayLinkOn_WithAnEmptyUrlPicker_BlocksPublishing()
    {
        IReadOnlyList<PropertyRuleViolation> violations = await ValidateCard(
            displayLink: true,
            link: "[]");

        PropertyRuleViolation violation = Assert.Single(violations);
        Assert.Equal("link", violation.PropertyAlias);
        Assert.Equal("Choose the link this card points at.", violation.Message);
    }

    [Fact]
    public async Task DisplayLinkOn_WithAChosenUrl_PermitsPublishing()
    {
        Assert.Empty(await ValidateCard(
            displayLink: true,
            link: """[{"name":"Docs","url":"https://umbraco.com","target":"_blank"}]"""));
    }

    [Fact]
    public async Task DisplayLinkOff_RemovesTheConditionalRequirement()
    {
        // Hidden and required cannot both apply: the engine downgrades it, so an editor is
        // never blocked by a property they cannot see.
        Assert.Empty(await ValidateCard(displayLink: false, link: "[]"));
    }

    [Fact]
    public async Task DisplayLinkOff_LeavesAPreviouslyChosenLinkAlone()
    {
        const string Link = """[{"name":"Docs","url":"https://umbraco.com"}]""";

        var values = new Dictionary<(string, string?), object?>
        {
            [("displayLink", null)] = false,
            [("link", null)] = Link,
        };

        IContent content = FakeContent.Create(JourneyCard, values);

        Assert.Empty(await Validator().ValidateAsync(content, []));

        // The validator reads values and never writes them: hiding a property must not
        // clear it (§18 of the specification).
        Assert.Equal(Link, content.GetValue("link"));
    }

    [Fact]
    public async Task AnUrlPickerItemWithNoIdentity_CountsAsEmpty()
    {
        Assert.Single(await ValidateCard(displayLink: true, link: """[{"url":"","name":""}]"""));
    }

    [Theory]
    // The editor families the shared emptiness corpus covers, reached through a real
    // document rather than through the normalizer directly.
    [InlineData("Umbraco.MediaPicker3", "[]", true)]
    [InlineData("Umbraco.MediaPicker3", """[{"mediaKey":"9a0b7e8f-5c6d-4b1e-9a21-3d1b9c120f8a"}]""", false)]
    [InlineData("Umbraco.ContentPicker", "", true)]
    [InlineData("Umbraco.ContentPicker", "umb://document/2b1b1f3e8f3a4a8c9c1c9f1e2d3c4b5a", false)]
    [InlineData("Umbraco.RichText", "<p>&nbsp;</p>", true)]
    [InlineData("Umbraco.RichText", "<p>Something</p>", false)]
    [InlineData("Umbraco.TrueFalse", "0", false)]
    [InlineData("Umbraco.Integer", "0", false)]
    [InlineData("Umbraco.Integer", "", true)]
    [InlineData("Umbraco.BlockList", """{"layout":{"Umbraco.BlockList":[]},"contentData":[],"settingsData":[]}""", true)]
    [InlineData("Umbraco.Tags", "[]", true)]
    public async Task EmptinessFollowsThePropertyEditor(string editorAlias, string stored, bool expectViolation)
    {
        ContentTypeSchema schema = TestSchema.JourneyCard(
            TestSchema.Property("link", editorAlias));

        var values = new Dictionary<(string, string?), object?>
        {
            [("displayLink", null)] = true,
            [("link", null)] = stored,
        };

        IReadOnlyList<PropertyRuleViolation> violations = await Validator(schema)
            .ValidateAsync(FakeContent.Create(JourneyCard, values), []);

        Assert.Equal(expectViolation ? 1 : 0, violations.Count);
    }

    // ------------------------------------------------------------------------ in blocks

    [Fact]
    public async Task ABlockInstanceWithAnEmptyPicker_BlocksPublishing()
    {
        string cards = BlockValue(
            (Guid.Parse("11111111-1111-4111-8111-111111111111"), true, "[]"));

        IReadOnlyList<PropertyRuleViolation> violations = await ValidatePage(cards);

        PropertyRuleViolation violation = Assert.Single(violations);
        Assert.Equal("link", violation.PropertyAlias);
        Assert.Contains("Journey Card (1)", violation.BlockPath.Single(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task TwoInstancesOfTheSameElementType_AreValidatedIndependently()
    {
        string cards = BlockValue(
            (Guid.Parse("11111111-1111-4111-8111-111111111111"), true, """[{"url":"https://a"}]"""),
            (Guid.Parse("22222222-2222-4222-8222-222222222222"), true, "[]"),
            (Guid.Parse("33333333-3333-4333-8333-333333333333"), false, "[]"));

        IReadOnlyList<PropertyRuleViolation> violations = await ValidatePage(cards);

        // Only the second card is at fault: the first has a link, the third has the toggle
        // off so the requirement does not apply.
        PropertyRuleViolation violation = Assert.Single(violations);
        Assert.Contains("Journey Card (2)", violation.BlockPath.Single(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task ABlockTheLayoutDoesNotPlace_IsNotValidated()
    {
        // contentData outlives the layout entry: deleting a block can leave its data
        // behind. A violation against it could never be cleared by editing, because no
        // editor can see it, so the document would simply stop being publishable.
        string cards = BlockValue(
            placedKeys: [Guid.Parse("11111111-1111-4111-8111-111111111111")],
            (Guid.Parse("11111111-1111-4111-8111-111111111111"), true, """[{"url":"https://a"}]"""),
            (Guid.Parse("99999999-9999-4999-8999-999999999999"), true, "[]"));

        Assert.Empty(await ValidatePage(cards));
    }

    [Fact]
    public async Task EveryBlockIsValidatedWhenTheLayoutCannotBeRead()
    {
        // The other direction: an unreadable layout must not silently stop enforcement.
        string cards = """
        {
          "contentData": [
            {
              "key": "11111111-1111-4111-8111-111111111111",
              "contentTypeKey": "CARD",
              "values": [
                { "alias": "displayLink", "value": true },
                { "alias": "link", "value": "[]" }
              ]
            }
          ],
          "settingsData": []
        }
        """.Replace("CARD", JourneyCard.ToString("D"), StringComparison.Ordinal);

        Assert.Single(await ValidatePage(cards));
    }

    [Fact]
    public async Task ANestedBlockIsValidated()
    {
        Guid outer = Guid.Parse("aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa");
        string inner = BlockValue((Guid.Parse("bbbbbbbb-bbbb-4bbb-8bbb-bbbbbbbbbbbb"), true, "[]"));

        string cards = $$"""
        {
          "layout": { "Umbraco.BlockList": [ { "contentKey": "{{outer}}" } ] },
          "contentData": [
            {
              "key": "{{outer}}",
              "contentTypeKey": "{{JourneyCard:D}}",
              "values": [
                { "alias": "displayLink", "value": false },
                { "alias": "cards", "value": {{JsonSerializer.Serialize(inner)}} }
              ]
            }
          ],
          "settingsData": []
        }
        """;

        PropertyRuleViolation violation = Assert.Single(await ValidatePage(cards));
        Assert.Equal(2, violation.BlockPath.Count);
    }

    [Fact]
    public async Task ABlocksSettingsElementIsValidated()
    {
        Guid content = Guid.Parse("cccccccc-cccc-4ccc-8ccc-cccccccccccc");
        Guid settings = Guid.Parse("dddddddd-dddd-4ddd-8ddd-dddddddddddd");

        string cards = $$"""
        {
          "layout": {
            "Umbraco.BlockList": [ { "contentKey": "{{content}}", "settingsKey": "{{settings}}" } ]
          },
          "contentData": [
            {
              "key": "{{content}}",
              "contentTypeKey": "{{JourneyCard:D}}",
              "values": [ { "alias": "displayLink", "value": false } ]
            }
          ],
          "settingsData": [
            {
              "key": "{{settings}}",
              "contentTypeKey": "{{JourneyCard:D}}",
              "values": [
                { "alias": "displayLink", "value": true },
                { "alias": "link", "value": "[]" }
              ]
            }
          ]
        }
        """;

        PropertyRuleViolation violation = Assert.Single(await ValidatePage(cards));
        Assert.True(violation.InBlockSettings);
    }

    // ------------------------------------------------------------------------- cultures

    [Fact]
    public async Task PublishingOneCulture_DoesNotValidateAnotherVariantsDraft()
    {
        ContentTypeSchema schema = TestSchema.JourneyCard(
            TestSchema.Property("displayLink", "Umbraco.TrueFalse", variesByCulture: true),
            TestSchema.Property("link", "Umbraco.MultiUrlPicker", variesByCulture: true));

        var values = new Dictionary<(string, string?), object?>
        {
            [("displayLink", "en-US")] = false,
            [("link", "en-US")] = "[]",

            // The Arabic draft is incomplete, and is not being published.
            [("displayLink", "ar")] = true,
            [("link", "ar")] = "[]",
        };

        IContent content = FakeContent.Create(
            JourneyCard,
            values,
            varies: true,
            availableCultures: ["en-US", "ar"]);

        Assert.Empty(await Validator(schema).ValidateAsync(content, ["en-US"]));

        // Publishing Arabic does report it, so the requirement is not simply being dropped.
        Assert.Single(await Validator(schema).ValidateAsync(content, ["ar"]));
    }

    [Fact]
    public async Task AnInvariantProperty_IsReportedOncePerPublishNotOncePerCulture()
    {
        // The content type varies, the properties do not: one value, so one violation
        // however many cultures are going live.
        var values = new Dictionary<(string, string?), object?>
        {
            [("displayLink", null)] = true,
            [("link", null)] = "[]",
        };

        IContent content = FakeContent.Create(
            JourneyCard,
            values,
            varies: true,
            availableCultures: ["en-US", "ar", "da-DK"]);

        PropertyRuleViolation violation = Assert.Single(
            await Validator().ValidateAsync(content, ["en-US", "ar", "da-DK"]));

        Assert.Null(violation.Culture);
    }

    [Fact]
    public async Task ABlockExposedOnlyToAnotherCulture_IsNotValidated()
    {
        Guid english = Guid.Parse("11111111-1111-4111-8111-111111111111");
        Guid arabic = Guid.Parse("22222222-2222-4222-8222-222222222222");

        string cards = $$"""
        {
          "layout": {
            "Umbraco.BlockList": [ { "contentKey": "{{english}}" }, { "contentKey": "{{arabic}}" } ]
          },
          "contentData": [
            {
              "key": "{{english}}",
              "contentTypeKey": "{{JourneyCard:D}}",
              "values": [
                { "alias": "displayLink", "value": true },
                { "alias": "link", "value": "[{\"url\":\"https://a\"}]" }
              ]
            },
            {
              "key": "{{arabic}}",
              "contentTypeKey": "{{JourneyCard:D}}",
              "values": [
                { "alias": "displayLink", "value": true },
                { "alias": "link", "value": "[]" }
              ]
            }
          ],
          "settingsData": [],
          "expose": [
            { "contentKey": "{{english}}", "culture": "en-US" },
            { "contentKey": "{{arabic}}", "culture": "ar" }
          ]
        }
        """;

        var values = new Dictionary<(string, string?), object?> { [(CardsAlias, null)] = cards };

        IContent content = FakeContent.Create(
            Page,
            values,
            varies: true,
            availableCultures: ["en-US", "ar"]);

        Assert.Empty(await PageValidator().ValidateAsync(content, ["en-US"]));
        Assert.Single(await PageValidator().ValidateAsync(content, ["ar"]));
    }

    // -------------------------------------------------------------------------- options

    [Fact]
    public async Task EnforcementCanBeTurnedOff()
    {
        var options = new PropertyRulesOptions { EnforceOnPublish = false };

        var validator = new ContentRuleValidator(
            new StubRuleService(RequireLinkWhenDisplayLink()),
            new StubSchemaProvider(TestSchema.JourneyCard()),
            new StubOptions<PropertyRulesOptions>(options));

        var values = new Dictionary<(string, string?), object?>
        {
            [("displayLink", null)] = true,
            [("link", null)] = "[]",
        };

        Assert.Empty(await validator.ValidateAsync(FakeContent.Create(JourneyCard, values), []));
    }

    // --------------------------------------------------------------------------- set-up

    /// <summary>The acceptance scenario's rule: Display Link on means Link is required.</summary>
    private static PropertyRule RequireLinkWhenDisplayLink() =>
        new(
            Guid.Parse("44444444-4444-4444-8444-444444444444"),
            JourneyCard,
            "Display Link Configuration",
            new RuleConditionGroup(
                ConditionLogic.And,
                [
                    new RuleCondition(
                        new PropertyReference(TestSchema.Key("displayLink"), "displayLink"),
                        ConditionOperator.IsTrue,
                        []),
                ]),
            [
                new RuleTarget(
                    new PropertyReference(TestSchema.Key("link"), "link"),
                    new PropertyActionSet
                    {
                        Visibility = VisibilityAction.Show,
                        Validation = ValidationAction.Required,
                        ValidationMessage = "Choose the link this card points at.",
                    },
                    new PropertyActionSet { Visibility = VisibilityAction.Hide }),
            ])
        {
            ContentTypeAlias = "journeyCard",
        };

    [Fact]
    public async Task AnInvariantBlockPropertyOnAVariantDocument_IsStillValidated()
    {
        // Umbraco keeps an invariant property's value under no culture, so asking for it by
        // culture returns null. A variant document whose Block List does not vary was
        // therefore read as empty and its blocks never validated — the publish went through
        // on a real host while the rules said otherwise.
        string cards = BlockValue((Guid.Parse("cccccccc-cccc-4ccc-8ccc-cccccccccccc"), true, "[]"));

        var values = new Dictionary<(string, string?), object?> { [(CardsAlias, null)] = cards };

        IContent content = FakeContent.Create(
            Page,
            values,
            varies: true,
            availableCultures: ["en-US", "da-DK"]);

        PropertyRuleViolation violation = Assert.Single(
            await PageValidator().ValidateAsync(content, ["en-US"]));

        Assert.Equal("link", violation.PropertyAlias);
    }

    private static ContentRuleValidator Validator(ContentTypeSchema? schema = null) =>
        new(
            new StubRuleService(RequireLinkWhenDisplayLink()),
            new StubSchemaProvider(schema ?? TestSchema.JourneyCard()),
            new StubOptions<PropertyRulesOptions>(new PropertyRulesOptions()));

    /// <summary>A Page document type whose <c>cards</c> property holds Journey Cards.</summary>
    private static ContentRuleValidator PageValidator() =>
        new(
            new StubRuleService(RequireLinkWhenDisplayLink()),
            new StubSchemaProvider(
                TestSchema.JourneyCard(TestSchema.Property(CardsAlias, "Umbraco.BlockList")),
                new ContentTypeSchema
                {
                    Key = Page,
                    Alias = "page",
                    Name = "Page",
                    Properties = [TestSchema.Property(CardsAlias, "Umbraco.BlockList")],
                }),
            new StubOptions<PropertyRulesOptions>(new PropertyRulesOptions()));

    private static Task<IReadOnlyList<PropertyRuleViolation>> ValidateCard(bool displayLink, string? link)
    {
        var values = new Dictionary<(string, string?), object?>
        {
            [("displayLink", null)] = displayLink,
            [("link", null)] = link,
        };

        return Validator().ValidateAsync(FakeContent.Create(JourneyCard, values), []);
    }

    private static Task<IReadOnlyList<PropertyRuleViolation>> ValidatePage(string cards)
    {
        var values = new Dictionary<(string, string?), object?> { [(CardsAlias, null)] = cards };
        return PageValidator().ValidateAsync(FakeContent.Create(Page, values), []);
    }

    /// <summary>Builds a Block List value with every block placed by the layout.</summary>
    private static string BlockValue(params (Guid Key, bool DisplayLink, string Link)[] blocks) =>
        BlockValue(null, blocks);

    /// <summary>
    /// Builds a Block List value placing only <paramref name="placedKeys"/>, which is how
    /// the orphaned-block case is set up.
    /// </summary>
    private static string BlockValue(
        IReadOnlyList<Guid>? placedKeys,
        params (Guid Key, bool DisplayLink, string Link)[] blocks)
    {
        IEnumerable<Guid> placed = placedKeys ?? blocks.Select(block => block.Key);

        string layout = string.Join(
            ",",
            placed.Select(key => $$"""{ "contentKey": "{{key:D}}" }"""));

        string contentData = string.Join(
            ",",
            blocks.Select(block => $$"""
            {
              "key": "{{block.Key:D}}",
              "contentTypeKey": "{{JourneyCard:D}}",
              "values": [
                { "alias": "displayLink", "value": {{(block.DisplayLink ? "true" : "false")}} },
                { "alias": "link", "value": {{JsonSerializer.Serialize(block.Link)}} }
              ]
            }
            """));

        return $$"""
        {
          "layout": { "Umbraco.BlockList": [ {{layout}} ] },
          "contentData": [ {{contentData}} ],
          "settingsData": []
        }
        """;
    }
}
