using Microsoft.Extensions.Logging;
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
    private readonly ContentRuleValidator _validator;
    private readonly ILogger<PropertyRulesPublishingHandler> _logger;

    /// <summary>Creates the handler.</summary>
    public PropertyRulesPublishingHandler(
        ContentRuleValidator validator,
        ILogger<PropertyRulesPublishingHandler> logger)
    {
        _validator = Guard.NotNull(validator);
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
                // A fault in rule evaluation must not become a site-wide publish outage.
                // Log it and let the publish through: failing open is the right call for an
                // editing affordance, and the rules were never a security boundary
                // (ADR-0019 D7).
                _logger.LogError(
                    ex,
                    "Property Rules could not validate {ContentKey} for publish and did not block it.",
                    content.Key);
                continue;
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
    /// Umbraco has already populated <see cref="IContent.PublishedCultures"/> with the
    /// cultures being published by the time this notification is raised, so only those are
    /// validated — publishing English is not blocked by an incomplete Arabic variant. If
    /// that set is somehow empty we fall back to every available culture rather than
    /// validating nothing, because silently skipping validation is the worse failure.
    /// </para>
    /// </summary>
    private static IReadOnlyList<string> PublishingCultures(IContent content)
    {
        if (!content.ContentType.Variations.HasFlag(ContentVariation.Culture))
        {
            return Array.Empty<string>();
        }

        string[] publishing = content.PublishedCultures.ToArray();

        return publishing.Length > 0
            ? publishing
            : content.AvailableCultures.ToArray();
    }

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
