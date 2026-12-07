using Microsoft.Extensions.Logging.Abstractions;
using UMBFY.Umbraco.PropertyRules.Configuration;
using UMBFY.Umbraco.PropertyRules.Notifications;
using UMBFY.Umbraco.PropertyRules.Validation;
using Umbraco.Cms.Core.Events;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Notifications;
using Xunit;

namespace UMBFY.Umbraco.PropertyRules.Tests;

/// <summary>
/// What happens on publish, and in particular what happens when rule enforcement cannot be
/// completed.
/// <para>
/// The handler used to swallow every fault and let the publish through. That turned any
/// defect in this package — including the Umbraco 18 interface move that was found later —
/// into silently unenforced requirements: content went live missing values an administrator
/// had declared mandatory, and nothing said so. The policy is now explicit and defaults to
/// blocking, and these tests pin both branches.
/// </para>
/// </summary>
public sealed class PublishingHandlerTests
{
    private sealed class ThrowingValidator(Exception failure) : IContentRuleValidator
    {
        public Task<IReadOnlyList<PropertyRuleViolation>> ValidateAsync(
            IContent content,
            IReadOnlyList<string> cultures,
            CancellationToken cancellationToken = default) =>
            throw failure;
    }

    private sealed class FixedValidator(params PropertyRuleViolation[] violations) : IContentRuleValidator
    {
        public IReadOnlyList<string>? SeenCultures { get; private set; }

        public Task<IReadOnlyList<PropertyRuleViolation>> ValidateAsync(
            IContent content,
            IReadOnlyList<string> cultures,
            CancellationToken cancellationToken = default)
        {
            SeenCultures = cultures;
            return Task.FromResult<IReadOnlyList<PropertyRuleViolation>>(violations);
        }
    }

    [Fact]
    public async Task APublishWithNoViolations_IsNotCancelled()
    {
        (ContentPublishingNotification notification, _) = await Publish(new FixedValidator());

        Assert.False(notification.Cancel);
    }

    [Fact]
    public async Task AnUnmetRequirement_CancelsThePublishAndNamesTheProperty()
    {
        (ContentPublishingNotification notification, EventMessages messages) =
            await Publish(new FixedValidator(Violation()));

        Assert.True(notification.Cancel);

        EventMessage message = Assert.Single(messages.GetAll());
        Assert.Equal(EventMessageType.Error, message.MessageType);
        Assert.Contains("Choose the link", message.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task WhenEnforcementFaults_ThePublishIsBlockedByDefault()
    {
        (ContentPublishingNotification notification, EventMessages messages) =
            await Publish(new ThrowingValidator(new InvalidOperationException("rule set unreadable")));

        Assert.True(notification.Cancel);

        EventMessage message = Assert.Single(messages.GetAll());

        // Actionable: it says what could not be done, that drafts still save, and which two
        // settings change the outcome.
        Assert.Contains("could not check", message.Message, StringComparison.Ordinal);
        Assert.Contains("Saving a draft still works", message.Message, StringComparison.Ordinal);
        Assert.Contains("OnValidationFailure", message.Message, StringComparison.Ordinal);
        Assert.Contains("EnforceOnPublish", message.Message, StringComparison.Ordinal);
        Assert.Contains("InvalidOperationException", message.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task WhenEnforcementFaults_TheMessageCarriesNoContentValue()
    {
        // An exception thrown while reading a value could carry the value in its message.
        // Nothing an editor typed may reach a notification or a log (§23).
        const string Secret = "super-secret-editorial-value";

        (_, EventMessages messages) = await Publish(new ThrowingValidator(new InvalidOperationException(Secret)));

        EventMessage message = Assert.Single(messages.GetAll());
        Assert.DoesNotContain(Secret, message.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task WhenEnforcementFaults_AllowLetsThePublishThrough()
    {
        (ContentPublishingNotification notification, EventMessages messages) = await Publish(
            new ThrowingValidator(new InvalidOperationException("rule set unreadable")),
            new PropertyRulesOptions { OnValidationFailure = ValidationFailurePolicy.Allow });

        Assert.False(notification.Cancel);
        Assert.Empty(messages.GetAll());
    }

    [Fact]
    public async Task ACancellationIsNotTreatedAsAFault()
    {
        // A cancelled request must propagate, not be reported to the editor as a broken
        // rule set.
        await Assert.ThrowsAsync<OperationCanceledException>(
            () => Publish(new ThrowingValidator(new OperationCanceledException())));
    }

    [Fact]
    public async Task OnlyTheCulturesBeingPublishedAreValidated()
    {
        var validator = new FixedValidator();

        await Publish(
            validator,
            content: FakeContent.Create(
                TestSchema.Key("journeyCard"),
                new Dictionary<(string, string?), object?>(),
                varies: true,
                availableCultures: ["en-US", "ar"],
                publishedCultures: ["en-US"]));

        Assert.Equal(["en-US"], validator.SeenCultures);
    }

    [Fact]
    public async Task AnInvariantDocumentIsValidatedOnceWithNoCulture()
    {
        var validator = new FixedValidator();

        await Publish(validator);

        Assert.Empty(validator.SeenCultures!);
    }

    private static PropertyRuleViolation Violation() => new()
    {
        ContentKey = Guid.NewGuid(),
        ContentName = "Test document",
        PropertyAlias = "link",
        PropertyKey = TestSchema.Key("link"),
        RuleId = Guid.NewGuid(),
        RuleName = "Display Link Configuration",
        Message = "Choose the link this card points at.",
        BlockPath = Array.Empty<string>(),
    };

    private static async Task<(ContentPublishingNotification Notification, EventMessages Messages)> Publish(
        IContentRuleValidator validator,
        PropertyRulesOptions? options = null,
        IContent? content = null)
    {
        content ??= FakeContent.Create(
            TestSchema.Key("journeyCard"),
            new Dictionary<(string, string?), object?>());

        var messages = new EventMessages();
        var notification = new ContentPublishingNotification(content, messages);

        var handler = new PropertyRulesPublishingHandler(
            validator,
            new StubOptions<PropertyRulesOptions>(options ?? new PropertyRulesOptions()),
            NullLogger<PropertyRulesPublishingHandler>.Instance);

        await handler.HandleAsync(notification, CancellationToken.None);

        return (notification, messages);
    }
}
