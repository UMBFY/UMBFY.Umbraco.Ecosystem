using UMBFY.Umbraco.EnvironmentManager.Domain.Cluster;
using UMBFY.Umbraco.EnvironmentManager.Domain.Hosting;
using Xunit;

namespace UMBFY.Umbraco.EnvironmentManager.Tests.Cluster;

/// <summary>
/// Which recorded heartbeats still describe the cluster.
/// </summary>
/// <remarks>
/// Heartbeats live in the shared database, so they outlive the process that wrote them. Nodes were
/// only ever marked Stale and still counted, for ever: a single site restarted a few times — each
/// start taking a new node identity from the hosting instance id — reported itself as a multi-node
/// cluster with Partial confidence, and readiness blocked every promotion on a site that had no
/// cluster at all.
/// </remarks>
public sealed class ClusterNodeObservationTests
{
    [Fact]
    public void A_node_heard_from_just_now_counts()
    {
        DateTimeOffset now = DateTimeOffset.UtcNow;

        Assert.False(ClusterNodeObservation.HasExpired(Node(now), now));
    }

    [Fact]
    public void A_node_that_is_merely_restarting_still_counts()
    {
        // Past the stale threshold but nowhere near gone. Dropping it here would quietly turn a
        // real cluster into "single node" during a deployment, and relax promotion safety at the
        // worst possible moment.
        DateTimeOffset now = DateTimeOffset.UtcNow;
        DateTimeOffset justStale = now - EnvironmentManagerConstants.DefaultNodeHeartbeatStale - TimeSpan.FromMinutes(1);

        Assert.False(ClusterNodeObservation.HasExpired(Node(justStale), now));
    }

    [Fact]
    public void A_node_silent_for_an_hour_has_gone()
    {
        DateTimeOffset now = DateTimeOffset.UtcNow;
        DateTimeOffset longGone = now - EnvironmentManagerConstants.DefaultNodeHeartbeatExpiry - TimeSpan.FromMinutes(1);

        Assert.True(ClusterNodeObservation.HasExpired(Node(longGone), now));
    }

    [Fact]
    public void The_expiry_window_is_far_longer_than_the_stale_one()
    {
        // The two thresholds mean different things: stale is "do not report this as healthy",
        // expired is "this is not part of the cluster". Collapsing them would drop a restarting
        // peer from the topology.
        Assert.True(
            EnvironmentManagerConstants.DefaultNodeHeartbeatExpiry
            > EnvironmentManagerConstants.DefaultNodeHeartbeatStale * 10);
    }

    [Fact]
    public void Restarts_of_one_site_do_not_add_up_to_a_cluster()
    {
        // What a developer's machine actually looks like after a few runs: several node identities,
        // only the newest still beating.
        DateTimeOffset now = DateTimeOffset.UtcNow;
        EnvironmentNode[] stored =
        [
            Node(now - TimeSpan.FromHours(6), "node-1"),
            Node(now - TimeSpan.FromHours(4), "node-2"),
            Node(now - TimeSpan.FromHours(2), "node-3"),
            Node(now, "node-4"),
        ];

        EnvironmentNode[] observed = stored.Where(n => !ClusterNodeObservation.HasExpired(n, now)).ToArray();

        Assert.Single(observed);
        Assert.Equal("node-4", observed[0].NodeIdentity);
    }

    private static EnvironmentNode Node(DateTimeOffset heartbeatUtc, string identity = "node-a") =>
        new(
            identity,
            machineIdentity: "machine",
            instanceIdentity: identity,
            NodeRole.SchedulingPublisher,
            applicationVersion: "1.0.0",
            umbracoVersion: "18.1.1",
            packageVersion: "1.0.0",
            heartbeatUtc,
            NodeHealthStatus.Healthy,
            cacheStatus: null,
            HostingProvider.Unknown,
            NodeObservationKind.RecentlyObserved);
}
