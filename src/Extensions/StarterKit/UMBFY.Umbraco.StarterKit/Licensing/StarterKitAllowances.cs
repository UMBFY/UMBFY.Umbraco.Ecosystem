using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using UMBFY.Umbraco.Shared.Ecosystem;

namespace UMBFY.Umbraco.StarterKit.Licensing;

/// <summary>
/// The lifetime totals a UMBFY portal plan can set for the Starter Kit (Admin › Commerce › Plans › Limits per
/// website). Keys are append-only, like feature keys.
/// </summary>
public static class StarterKitAllowanceKeys
{
    /// <summary>Websites created with Starter Sites › Create a website, or by cloning a website.</summary>
    public const string Websites = "starter-kit.websites";

    /// <summary>New Page and Article pages created in the backoffice (also by copying one).</summary>
    public const string Pages = "starter-kit.pages";

    public static IReadOnlyList<string> All { get; } = [Websites, Pages];
}

/// <summary>The answer to a reservation. Pass it back to <see cref="IStarterKitAllowances.CompleteAsync"/>.</summary>
public sealed record StarterKitAllowanceReservation(bool Allowed, string? Error, string? Key, IReadOnlyCollection<string> References)
{
    /// <summary>Not limited: nothing was asked and nothing has to be reported.</summary>
    public static StarterKitAllowanceReservation Unlimited { get; } = new(true, null, null, []);

    internal static StarterKitAllowanceReservation Refused(string error) => new(false, error, null, []);
}

/// <summary>
/// Applies the plan's limits for the Starter Kit. A limit applies only when the installation's UMBFY portal
/// subscription is usable and lists the key, and no licence key is installed on this site (a licence key's plan wins).
/// Without a limit nothing is asked or sent, so it keeps working offline; with one, the portal counts (through the
/// UMBFY Hub) and a portal that cannot be reached is not permission.
/// </summary>
public interface IStarterKitAllowances
{
    /// <summary>The plan's total for the key, or null when it is not limited here.</summary>
    int? Limit(string key);

    /// <summary>Holds one unit per reference (package ids only, never titles), all of them or none.</summary>
    Task<StarterKitAllowanceReservation> ReserveAsync(string key, IReadOnlyCollection<string> references, CancellationToken cancellationToken);

    /// <summary>Confirms the units when the work succeeded, gives them back when it did not. Never throws.</summary>
    Task CompleteAsync(StarterKitAllowanceReservation reservation, bool succeeded, CancellationToken cancellationToken);

    /// <summary>Pages created while this is open are part of a counted website (or the demo showcase), not counted again.</summary>
    IDisposable SuppressPages();

    bool PagesSuppressed { get; }
}

internal sealed class StarterKitAllowances : IStarterKitAllowances
{
    private static readonly AsyncLocal<int> Suppressed = new();

    private readonly IUmbfyLicensing _licensing;
    private readonly IServiceProvider _services;
    private readonly ILogger<StarterKitAllowances> _logger;

    public StarterKitAllowances(IUmbfyLicensing licensing, IServiceProvider services, ILogger<StarterKitAllowances> logger)
    {
        _licensing = licensing;
        _services = services;
        _logger = logger;
    }

    public bool PagesSuppressed => Suppressed.Value > 0;

    public int? Limit(string key) =>
        _licensing.Hub?.Limit(key) is { } limit && !_licensing.Licences().Any(e => e.Licence is not null) ? limit : null;

    public async Task<StarterKitAllowanceReservation> ReserveAsync(
        string key,
        IReadOnlyCollection<string> references,
        CancellationToken cancellationToken)
    {
        if (Limit(key) is not { } limit || references.Count == 0)
        {
            return StarterKitAllowanceReservation.Unlimited;
        }

        string plan = _licensing.Hub?.Plan ?? "UMBFY";
        UmbfyAllowanceReservation answer = UmbfyAllowanceReservation.Unavailable;
        if (_services.GetService<IUmbfyAllowanceClient>() is { } client)
        {
            try
            {
                answer = await client.ReserveAsync(StarterKitConstants.PackageId, key, references, cancellationToken).ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logger.LogWarning(ex, "The UMBFY portal could not count {Key}; the work was refused.", key);
            }
        }

        return answer.Outcome switch
        {
            UmbfyAllowanceOutcome.Allowed => new StarterKitAllowanceReservation(true, null, key, references),
            UmbfyAllowanceOutcome.LimitReached => StarterKitAllowanceReservation.Refused(
                LimitReached(key, answer.PlanName ?? plan, answer.Limit ?? limit, _licensing.Hub?.ManageSubscriptionUrl)),
            UmbfyAllowanceOutcome.NotLicensed => StarterKitAllowanceReservation.Refused(
                $"The UMBFY portal has no Starter Kit plan for this website, so no {Noun(key, 2)} can be counted. " +
                "Check the website's licence in the UMBFY portal, then try again."),
            _ => StarterKitAllowanceReservation.Refused(
                $"Your {plan} plan limits how many {Noun(key, 2)} can be created, and the UMBFY portal that counts them " +
                "could not be reached. Nothing was created; try again in a few minutes."),
        };
    }

    public async Task CompleteAsync(StarterKitAllowanceReservation reservation, bool succeeded, CancellationToken cancellationToken)
    {
        if (reservation.Key is not { } key || _services.GetService<IUmbfyAllowanceClient>() is not { } client)
        {
            return;
        }

        try
        {
            bool sent = succeeded
                ? await client.ConfirmAsync(StarterKitConstants.PackageId, key, reservation.References, cancellationToken).ConfigureAwait(false)
                : await client.ReleaseAsync(StarterKitConstants.PackageId, key, reservation.References, cancellationToken).ConfigureAwait(false);
            if (!sent)
            {
                _logger.LogWarning(
                    "The UMBFY portal did not take the {Outcome} of {Count} {Key}; it gives unconfirmed units back after 7 days.",
                    succeeded ? "confirmation" : "release",
                    reservation.References.Count,
                    key);
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogWarning(ex, "Reporting {Key} to the UMBFY portal failed.", key);
        }
    }

    public IDisposable SuppressPages()
    {
        Suppressed.Value++;
        return new Restore();
    }

    internal static string LimitReached(string key, string plan, int limit, string? manageUrl) =>
        $"Your {plan} plan includes {limit} {Noun(key, limit)}, and this website has used {(limit == 1 ? "it" : "them all")}. " +
        $"Upgrade the plan in the UMBFY portal to create more{(string.IsNullOrWhiteSpace(manageUrl) ? "." : $": {manageUrl}")}";

    internal static string Noun(string key, int count) => (key, count) switch
    {
        (StarterKitAllowanceKeys.Websites, 1) => "new website",
        (StarterKitAllowanceKeys.Websites, _) => "new websites",
        (StarterKitAllowanceKeys.Pages, 1) => "new page",
        (StarterKitAllowanceKeys.Pages, _) => "new pages",
        _ => key,
    };

    private sealed class Restore : IDisposable
    {
        private bool _done;

        public void Dispose()
        {
            if (!_done)
            {
                _done = true;
                Suppressed.Value--;
            }
        }
    }
}
