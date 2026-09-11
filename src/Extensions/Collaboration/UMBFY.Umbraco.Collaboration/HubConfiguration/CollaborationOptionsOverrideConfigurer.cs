using Microsoft.Extensions.Options;
using UMBFY.Umbraco.Collaboration.Configuration;
using UMBFY.Umbraco.Shared.Configuration;

namespace UMBFY.Umbraco.Collaboration.HubConfiguration;

public sealed class CollaborationOptionsOverrideConfigurer : IConfigureOptions<CollaborationOptions>
{
    private readonly UmbfyOptionsOverrideStore<CollaborationOptions> _store;

    public CollaborationOptionsOverrideConfigurer(UmbfyOptionsOverrideStore<CollaborationOptions> store) =>
        _store = store;

    public void Configure(CollaborationOptions options)
    {
        CollaborationOptions? overlay = _store.Current;
        if (overlay is null)
        {
            return;
        }

        options.Enabled = overlay.Enabled;
        options.Presence = overlay.Presence;
        options.Distributed = overlay.Distributed;
        options.Privacy = overlay.Privacy;
    }
}

public sealed class PresenceOptionsOverrideConfigurer : IConfigureOptions<PresenceOptions>
{
    private readonly UmbfyOptionsOverrideStore<PresenceOptions> _store;

    public PresenceOptionsOverrideConfigurer(UmbfyOptionsOverrideStore<PresenceOptions> store) =>
        _store = store;

    public void Configure(PresenceOptions options)
    {
        PresenceOptions? overlay = _store.Current;
        if (overlay is null)
        {
            return;
        }

        options.HeartbeatInterval = overlay.HeartbeatInterval;
        options.AwayAfter = overlay.AwayAfter;
        options.SessionExpiresAfter = overlay.SessionExpiresAfter;
        options.CleanupInterval = overlay.CleanupInterval;
    }
}

public sealed class DistributedCollaborationOptionsOverrideConfigurer : IConfigureOptions<DistributedCollaborationOptions>
{
    private readonly UmbfyOptionsOverrideStore<DistributedCollaborationOptions> _store;

    public DistributedCollaborationOptionsOverrideConfigurer(
        UmbfyOptionsOverrideStore<DistributedCollaborationOptions> store) =>
        _store = store;

    public void Configure(DistributedCollaborationOptions options)
    {
        DistributedCollaborationOptions? overlay = _store.Current;
        if (overlay is null)
        {
            return;
        }

        options.Enabled = overlay.Enabled;
        options.ConnectionString = overlay.ConnectionString;
        options.ConnectionStringName = overlay.ConnectionStringName;
        options.KeyPrefix = overlay.KeyPrefix;
        options.InstanceName = overlay.InstanceName;
    }
}

public sealed class CollaborationPrivacyOptionsOverrideConfigurer : IConfigureOptions<CollaborationPrivacyOptions>
{
    private readonly UmbfyOptionsOverrideStore<CollaborationPrivacyOptions> _store;

    public CollaborationPrivacyOptionsOverrideConfigurer(
        UmbfyOptionsOverrideStore<CollaborationPrivacyOptions> store) =>
        _store = store;

    public void Configure(CollaborationPrivacyOptions options)
    {
        CollaborationPrivacyOptions? overlay = _store.Current;
        if (overlay is null)
        {
            return;
        }

        options.ShowResourceNames = overlay.ShowResourceNames;
        options.ShowEditingState = overlay.ShowEditingState;
    }
}
