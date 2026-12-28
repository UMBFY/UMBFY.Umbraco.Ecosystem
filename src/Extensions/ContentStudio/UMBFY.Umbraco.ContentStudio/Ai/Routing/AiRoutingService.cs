using System.Text.Json;
using UMBFY.Umbraco.ContentStudio.Ai.Connections;
using UMBFY.Umbraco.ContentStudio.Ai.Consent;
using UMBFY.Umbraco.ContentStudio.AI.Abstractions.Contracts;
using UMBFY.Umbraco.ContentStudio.Jobs;
using UMBFY.Umbraco.ContentStudio.Licensing;
using UMBFY.Umbraco.ContentStudio.PagePlanning;
using UMBFY.Umbraco.ContentStudio.Persistence;
using UMBFY.Umbraco.ContentStudio.Persistence.Dtos;
using Umbraco.Cms.Core.Models.Membership;

namespace UMBFY.Umbraco.ContentStudio.Ai.Routing;

public sealed class AiRoutingService : IAiRoutingService
{
    /// <summary>One default and three that can continue.</summary>
    internal const int MaxChoices = 4;

    private readonly IAiRoutingStore _store;
    private readonly IAiConnectionStore _connections;
    private readonly IAiConnectionService _views;
    private readonly IAiTransmissionConsentService _consent;
    private readonly IContentStudioAiProviderRegistry _providers;
    private readonly IContentStudioPlan? _plan;

    public AiRoutingService(
        IAiRoutingStore store,
        IAiConnectionStore connections,
        IAiConnectionService views,
        IAiTransmissionConsentService consent,
        IContentStudioAiProviderRegistry providers,
        IContentStudioPlan? plan = null)
    {
        _plan = plan;
        _store = store ?? throw new ArgumentNullException(nameof(store));
        _connections = connections ?? throw new ArgumentNullException(nameof(connections));
        _views = views ?? throw new ArgumentNullException(nameof(views));
        _consent = consent ?? throw new ArgumentNullException(nameof(consent));
        _providers = providers ?? throw new ArgumentNullException(nameof(providers));
    }

    public async Task<AiChoicesView> GetAsync(Guid siteRootKey, IUser user, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(user);
        AiConnectionView[] ready =
        [
            .. (await _views.ListAuthorizedAsync(user, cancellationToken).ConfigureAwait(false))
                .Where(c => c.Status == AiConnectionStatus.Available && (c.SiteScopeKey == Guid.Empty || c.SiteScopeKey == siteRootKey)),
        ];
        var options = new List<AiModelOption>();
        foreach (AiConnectionView view in ready)
        {
            if (!await _consent.HasValidConsentAsync(view.Id, siteRootKey, cancellationToken).ConfigureAwait(false))
                continue;
            options.AddRange(view.AllowedModels.DefaultIfEmpty(string.Empty).Select(m => Option(view, m, picture: false)));
            if (_providers.FindProvider(view.ProviderId) is IAiImageGenerator pictures)
            {
                options.AddRange(view.AllowedPictureModels
                    .Where(m => pictures.CanGenerateImages(new Dictionary<string, string>(view.Settings) { [IAiImageGenerator.ImageModelSettingId] = m }))
                    .Select(m => Option(view, m, picture: true)));
            }
        }

        AiDefaultsDto? stored = await _store.GetDefaultsAsync(siteRootKey, cancellationToken).ConfigureAwait(false);
        IReadOnlyDictionary<string, IReadOnlyList<AiModelChoice>> tasks = Read(stored);
        return new AiChoicesView
        {
            Options = options,
            Tasks = tasks,
            Defaults = AiTasks.All.ToDictionary(t => t, t => Default(t, tasks[t], options), StringComparer.Ordinal),
            Revision = stored?.Revision ?? 0,
            Blocked = options.Any(o => !o.Picture) ? null
                : ready.Length == 0 ? AiChoicesBlockers.NoConnection
                : AiChoicesBlockers.Consent,
        };

        static AiModelOption Option(AiConnectionView view, string model, bool picture) => new()
        {
            ConnectionId = view.Id,
            ConnectionName = view.DisplayName,
            Host = view.EndpointHost,
            ModelId = model,
            Picture = picture,
            Shared = view.OwnerUserKey == Guid.Empty,
        };
    }

    public async Task<AiChoicesView> SaveAsync(AiDefaultsWriteRequest request, IUser user, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(user);
        if (request.SiteRootKey == Guid.Empty)
            throw new AiConnectionValidationException("Choose a website.");

        var tasks = new Dictionary<string, AiModelChoice[]>(StringComparer.Ordinal);
        foreach ((string task, List<AiModelChoice> choices) in request.Tasks)
        {
            if (!AiTasks.All.Contains(task))
                throw new AiConnectionValidationException($"Unknown kind of work '{task}'.");
            AiModelChoice[] list = [.. (choices ?? []).Select(c => c with { ModelId = c.ModelId?.Trim() ?? string.Empty }).Distinct()];
            if (list.Length > MaxChoices)
                throw new AiConnectionValidationException($"Choose at most {MaxChoices} models for one kind of work.");
            foreach (AiModelChoice choice in list)
            {
                AiConnectionDto? connection = await _connections.GetConnectionAsync(choice.ConnectionId, cancellationToken).ConfigureAwait(false);
                if (connection is null
                    || connection.OwnerUserKey != Guid.Empty
                    || !InScope(connection, request.SiteRootKey)
                    || Select(task, connection, choice.ModelId) is null)
                {
                    throw new AiConnectionValidationException("One of the models can no longer be used. Choose another one.");
                }
            }

            if (list.Length > 0)
                tasks[task] = list;
        }

        if (_plan is not null && tasks.Count > 0)
            await _plan.EnsureAsync(ContentStudioFeatures.Routing, cancellationToken).ConfigureAwait(false);

        var defaults = new AiDefaultsDto
        {
            SiteRootKey = request.SiteRootKey,
            ChoicesJson = JsonSerializer.Serialize(tasks),
            Revision = request.ExpectedRevision + 1,
            UpdatedUtc = DateTime.UtcNow,
            UpdatedBy = user.Key,
        };
        if (!await _store.SaveDefaultsAsync(defaults, request.ExpectedRevision, cancellationToken).ConfigureAwait(false))
            throw new AiConnectionConcurrencyException("Somebody else changed these choices. Reload and try again.");
        return await GetAsync(request.SiteRootKey, user, cancellationToken).ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<AiConnectorView>> ListConnectorsAsync(CancellationToken cancellationToken = default)
    {
        IReadOnlySet<string> off = await _store.ListDisabledConnectorsAsync(cancellationToken).ConfigureAwait(false);
        IReadOnlyList<AiConnectionDto> connections = await _connections.ListConnectionsAsync(cancellationToken).ConfigureAwait(false);
        return
        [
            .. _providers.GetAvailableProviders().Select(p => new AiConnectorView(
                p.ProviderId,
                p.DisplayName,
                p.Description,
                !off.Contains(p.ProviderId),
                connections.Count(c => string.Equals(c.ProviderId, p.ProviderId, StringComparison.OrdinalIgnoreCase)))),
        ];
    }

    public async Task SetConnectorEnabledAsync(string providerId, bool enabled, Guid actorKey, CancellationToken cancellationToken = default)
    {
        AiProviderDescriptor provider = _providers.GetAvailableProviders()
                .FirstOrDefault(p => string.Equals(p.ProviderId, providerId, StringComparison.OrdinalIgnoreCase))
            ?? throw new AiConnectionNotFoundException("This AI connector is not installed.");
        DateTime now = DateTime.UtcNow;
        await _store.SetConnectorAsync(
                new AiConnectorDto { ProviderId = provider.ProviderId, Enabled = enabled, UpdatedUtc = now, UpdatedBy = actorKey },
                new AiConnectionAuditDto
                {
                    Id = Guid.NewGuid(),
                    OccurredUtc = now,
                    ActorKey = actorKey,
                    Action = enabled ? AiConnectionAuditAction.ConnectorEnable : AiConnectionAuditAction.ConnectorDisable,
                    ProviderId = provider.ProviderId,
                },
                cancellationToken)
            .ConfigureAwait(false);
    }

    public async Task<AiRoute> ResolveAsync(
        string task, Guid siteRootKey, Guid connectionId, string? modelId, IUser user, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(user);
        AiConnectionDto stored = await _connections.GetConnectionAsync(connectionId, cancellationToken).ConfigureAwait(false)
            ?? throw new PagePlanningValidationException("AI connection was not found.");
        IReadOnlySet<string> off = await _store.ListDisabledConnectorsAsync(cancellationToken).ConfigureAwait(false);
        if (!stored.Enabled
            || off.Contains(stored.ProviderId)
            || !InScope(stored, siteRootKey)
            || (stored.OwnerUserKey != Guid.Empty && stored.OwnerUserKey != user.Key))
        {
            throw new PagePlanningForbiddenException("The selected AI connection is not available for this scope.");
        }

        AiConnectionDto connection = Select(task, stored, modelId)
            ?? throw new PagePlanningValidationException(task == AiTasks.Picture
                ? "The selected AI connection cannot make pictures with this model. Choose another one."
                : "The selected AI connection does not allow this model any more. Choose another one.");
        GenerationJobRouteStep current = Step(task, connection);
        if (_plan is not null)
        {
            await _plan.EnsureAsync(Feature(task), cancellationToken).ConfigureAwait(false);
            await _plan.EnsureConnectionsAsync(await SwitchedOnAsync(cancellationToken).ConfigureAwait(false), adding: false, cancellationToken)
                .ConfigureAwait(false);
            // The choices stay stored for when the plan includes them again.
            if (!await _plan.HasAsync(ContentStudioFeatures.Routing, cancellationToken).ConfigureAwait(false))
                return new AiRoute(connection, new GenerationJobRoute(current, []));
        }

        var next = new List<GenerationJobRouteStep>();
        AiDefaultsDto? defaults = await _store.GetDefaultsAsync(siteRootKey, cancellationToken).ConfigureAwait(false);
        foreach (AiModelChoice choice in Read(defaults)[task])
        {
            // Only what an administrator chose for this work, and what may receive the content already.
            if (await _connections.GetConnectionAsync(choice.ConnectionId, cancellationToken).ConfigureAwait(false) is not
                    { Enabled: true } candidate
                || candidate.OwnerUserKey != Guid.Empty
                || off.Contains(candidate.ProviderId)
                || _providers.FindProvider(candidate.ProviderId) is null
                || !InScope(candidate, siteRootKey)
                || Select(task, candidate, choice.ModelId) is not { } usable
                || !await _consent.HasValidConsentAsync(candidate.Id, siteRootKey, cancellationToken).ConfigureAwait(false))
            {
                continue;
            }

            GenerationJobRouteStep step = Step(task, usable);
            if (step.ConnectionId != current.ConnectionId || step.ModelId != current.ModelId)
                next.Add(step);
        }

        return new AiRoute(connection, new GenerationJobRoute(current, next));
    }

    private static string Feature(string task) => task switch
    {
        AiTasks.Page => ContentStudioFeatures.Pages,
        AiTasks.Translate => ContentStudioFeatures.Translation,
        AiTasks.Picture => ContentStudioFeatures.Pictures,
        _ => ContentStudioFeatures.Text,
    };

    private async Task<int> SwitchedOnAsync(CancellationToken cancellationToken) =>
        (await _connections.ListConnectionsAsync(cancellationToken).ConfigureAwait(false)).Count(c => c.Enabled);

    private static AiModelChoice? Default(string task, IReadOnlyList<AiModelChoice> chosen, List<AiModelOption> options)
    {
        AiModelChoice[] possible = [.. options.Where(o => o.Picture == (task == AiTasks.Picture)).Select(o => new AiModelChoice(o.ConnectionId, o.ModelId))];
        return chosen.FirstOrDefault(possible.Contains) ?? possible.FirstOrDefault();
    }

    private static bool InScope(AiConnectionDto connection, Guid siteRootKey) =>
        connection.SiteScopeKey == Guid.Empty || connection.SiteScopeKey == siteRootKey;

    private AiConnectionDto? Select(string task, AiConnectionDto connection, string? modelId)
    {
        bool picture = task == AiTasks.Picture;
        AiConnectionDto? selected = AiConnectionModelList.Select(connection, new AiModelUse(modelId ?? string.Empty, picture));
        if (selected is null || !picture)
            return selected;
        return _providers.FindProvider(connection.ProviderId) is IAiImageGenerator pictures
            && pictures.CanGenerateImages(AiConnectionModelList.Settings(selected))
                ? selected
                : null;
    }

    private static GenerationJobRouteStep Step(string task, AiConnectionDto connection)
    {
        string model = task == AiTasks.Picture ? AiConnectionModelList.Picture(connection)[0] : connection.ModelId ?? string.Empty;
        return new GenerationJobRouteStep(
            connection.Id,
            connection.ProviderId,
            model,
            PagePlanConnectionFence.Capture(connection),
            model.Length == 0 ? connection.DisplayName : $"{connection.DisplayName} · {model}");
    }

    private static Dictionary<string, IReadOnlyList<AiModelChoice>> Read(AiDefaultsDto? stored)
    {
        Dictionary<string, AiModelChoice[]>? tasks = null;
        try
        {
            tasks = stored is null ? null : JsonSerializer.Deserialize<Dictionary<string, AiModelChoice[]>>(stored.ChoicesJson);
        }
        catch (JsonException)
        {
            // Unreadable choices count as no choices. Saving replaces them.
        }

        return AiTasks.All.ToDictionary(t => t, t => (IReadOnlyList<AiModelChoice>)(tasks?.GetValueOrDefault(t) ?? []), StringComparer.Ordinal);
    }
}
