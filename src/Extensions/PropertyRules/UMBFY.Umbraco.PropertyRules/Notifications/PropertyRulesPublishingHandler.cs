using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using UMBFY.Umbraco.PropertyRules.Configuration;
using UMBFY.Umbraco.PropertyRules.Internal;
using UMBFY.Umbraco.PropertyRules.Validation;
using Umbraco.Cms.Core.Events;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Notifications;

namespace UMBFY.Umbraco.PropertyRules.Notifications;

/// <summary>
/// Enforces conditional-required rules when content is published.
/// <para>
/// Publishing only — saving a draft is left alone, matching Umbraco's own behaviour, so an
/// editor can always park incomplete work (ADR-0019 D7). This handler is the reason
/// conditional validation is real validation and not a browser-side suggestion: it also
/// covers the Management API, programmatic publishing and scheduled publishing, which never
/// run the client runtime.
/// </para>
/// </summary>
public sealed class PropertyRulesPublishingHandler : INotificationAsyncHandler<ContentPublishingNotification>
{
    private readonly IContentRuleValidator _validator;
    private readonly IOptionsMonitor<PropertyRulesOptions> _options;
    private readonly ILogger<PropertyRulesPublishingHandler> _logger;

    /// <summary>Creates the handler.</summary>
    public PropertyRulesPublishingHandler(
        IContentRuleValidator validator,
        IOptionsMonitor<PropertyRulesOptions> options,
        ILogger<PropertyRulesPublishingHandler> logger)
    {
        _validator = Guard.NotNull(validator);
        _options = Guard.NotNull(options);
        _logger = Guard.NotNull(logger);
    }

    /// <inheritdoc />
    public async Task HandleAsync(ContentPublishingNotification notification, CancellationToken cancellationToken)
    {
        Guard.NotNull(notification);

        foreach (IContent content in notification.PublishedEntities)
        {
            cancellationToken.ThrowIfCancellationRequested();

            IReadOnlyList<PropertyRuleViolation> violations;

            try
            {
                violations = await _validator
                    .ValidateAsync(content, PublishingCultures(content), cancellationToken)
                    .ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                // Rule enforcement could not be completed. Which way this goes is the
                // site's decision, not ours, and the default is to block: a conditional
                // mandatory that silently stops being enforced publishes incomplete content
                // with nobody told, which is the worse of the two failures. Draft saving is
                // untouched either way — this handler only sees publishes.
                PropertyRulesOptions options = _options.CurrentValue;

                if (options.OnValidationFailure == ValidationFailurePolicy.Allow)
                {
                    _logger.LogError(
                        ex,
                        "Property Rules could not validate {ContentKey} for publish. "
                        + "UMBFY:PropertyRules:OnValidationFailure is Allow, so the publish was not blocked "
                        + "and any conditional requirement on this document went unenforced.",
                        content.Key);
                    continue;
                }

                _logger.LogError(
                    ex,
                    "Property Rules could not validate {ContentKey} for publish and blocked it. "
                    + "Fix the rule set, or set UMBFY:PropertyRules:OnValidationFailure to Allow to publish "
                    + "without conditional enforcement, or UMBFY:PropertyRules:EnforceOnPublish to false to "
                    + "stop enforcing altogether.",
                    content.Key);

                notification.CancelOperation(BuildFailureMessage(content, ex));
                return;
            }

            if (violations.Count == 0)
            {
                continue;
            }

            notification.CancelOperation(BuildMessage(content, violations));

            _logger.LogInformation(
                "Property Rules blocked publishing {ContentKey} with {ViolationCount} unmet conditional requirements.",
                content.Key,
                violations.Count);

            // One cancellation stops the whole operation, so there is nothing to gain from
            // validating the remaining entities.
            return;
        }
    }

    /// <summary>
    /// The cultures this publish will make live.
    /// <para>
    /// An invariant content type is validated once with no culture. For a variant type,
    /// Umbraco has already recorded the cultures being published by the time this
    /// notification is raised, so only those are validated — publishing English is not
    /// blocked by an incomplete Danish variant. If that set cannot be read or is empty we
    /// fall back to every available culture rather than validating nothing, because
    /// silently skipping validation is the worse failure.
    /// </para>
    /// <para>
    /// The published cultures are read by name rather than through <c>IContent</c>.
    /// Umbraco 18 moved <c>PublishedCultures</c>, <c>Published</c> and their neighbours off
    /// <c>IContent</c> onto a new <c>IPublishableContentBase</c>, which does not exist in
    /// Umbraco 17. This package compiles against 17 (ADR-0003), so a direct call compiles
    /// to <c>callvirt IContent::get_PublishedCultures</c> and throws
    /// <see cref="MissingMethodException"/> on an 18 host — observed on 18.1.1, where it
    /// disabled publish enforcement entirely because the handler fails open. The concrete
    /// content class carries the property on both channels, so the lookup is done once per
    /// runtime type and cached by <see cref="PublishedCultureReader"/>. Everything else
    /// this handler and the validator touch is on <c>IContentBase</c>, which both channels
    /// still declare.
    /// </para>
    /// </summary>
    private IReadOnlyList<string> PublishingCultures(IContent content)
    {
        if (!content.ContentType.Variations.HasFlag(ContentVariation.Culture))
        {
            return Array.Empty<string>();
        }

        IReadOnlyList<string> publishing = PublishedCultureReader.Read(content);

        if (publishing.Count == 0 && !PublishedCultureReader.IsAvailableOn(content))
        {
            _logger.LogDebug(
                "This Umbraco version does not expose the published cultures on {Type}; every available culture will be validated.",
                content.GetType().Name);
        }

        return publishing.Count > 0
            ? publishing
            : content.AvailableCultures.ToArray();
    }

    /// <summary>
    /// The message an editor sees when enforcement could not run. It has to be actionable
    /// without being an incident report: it names what failed, the document, and the two
    /// settings that change the outcome. The exception <em>type</em> is included because it
    /// is what an administrator greps the log for; the message is not, because an
    /// exception from a value parse could carry a property value and content values never
    /// leave this package (§23 of the specification).
    /// </summary>
    private static EventMessage BuildFailureMessage(IContent content, Exception failure) =>
        new(
            $"\"{content.Name}\" cannot be published yet",
            "UMBFY Property Rules could not check this document's conditional requirements, so "
            + "publishing was stopped rather than letting an unchecked document go live."
            + Environment.NewLine
            + $"The failure was a {failure.GetType().Name}; the server log has the detail, under "
            + "UMBFY.Umbraco.PropertyRules."
            + Environment.NewLine
            + "Saving a draft still works. An administrator can set "
            + "UMBFY:PropertyRules:OnValidationFailure to Allow to publish without conditional "
            + "enforcement, or UMBFY:PropertyRules:EnforceOnPublish to false to stop enforcing.",
            EventMessageType.Error);

    private static EventMessage BuildMessage(
        IContent content,
        IReadOnlyList<PropertyRuleViolation> violations)
    {
        // Cap the listing. An editor acts on the first few; a wall of forty lines in a
        // notification is unreadable and the rest are found by fixing these.
        const int MaxListed = 10;

        IEnumerable<string> lines = violations
            .Take(MaxListed)
            .Select(violation => "• " + violation.Describe());

        string body = string.Join(Environment.NewLine, lines);

        if (violations.Count > MaxListed)
        {
            body += Environment.NewLine
                + $"• …and {violations.Count - MaxListed} more.";
        }

        return new EventMessage(
            $"\"{content.Name}\" cannot be published yet",
            body,
            EventMessageType.Error);
    }
}
