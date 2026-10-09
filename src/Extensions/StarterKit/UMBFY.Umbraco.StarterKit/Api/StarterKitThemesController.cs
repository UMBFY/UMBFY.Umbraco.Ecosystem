using Asp.Versioning;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using UMBFY.Umbraco.StarterKit.Backoffice;
using UMBFY.Umbraco.StarterKit.ThemeEngine;
using Umbraco.Cms.Api.Management.Controllers;
using Umbraco.Cms.Api.Management.Routing;

namespace UMBFY.Umbraco.StarterKit.Api;

[ApiController]
[ApiVersion("1.0")]
[VersionedApiBackOfficeRoute("umbfy/starter-kit/themes")]
[ApiExplorerSettings(GroupName = "UMBFY Starter Kit")]
public sealed class StarterKitThemesController : ManagementApiControllerBase
{
    private readonly IThemeManagementService _themes;
    private readonly IThemeAuthorizationService _authorization;
    private readonly IThemeMutationGate _gate;
    private readonly IThemeColorPreviewService _previews;

    public StarterKitThemesController(
        IThemeManagementService themes,
        IThemeAuthorizationService authorization,
        IThemeMutationGate gate,
        IThemeColorPreviewService previews)
    {
        _themes = themes;
        _authorization = authorization;
        _gate = gate;
        _previews = previews;
    }

    [HttpGet("")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(StarterKitThemeListResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> List(CancellationToken cancellationToken)
    {
        if (!_authorization.CanRead(_authorization.CurrentUser))
        {
            return Unauthorized();
        }

        IReadOnlyList<ThemeDefinition> themes = await _themes.ListAvailableThemesAsync(cancellationToken)
            .ConfigureAwait(false);
        return Ok(new StarterKitThemeListResponse
        {
            Items = themes.Select(Map).ToArray(),
            Permissions = CurrentPermissions(),
        });
    }

    [HttpGet("{themeId}")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(StarterKitThemeDetailResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Get(string themeId, CancellationToken cancellationToken)
    {
        if (!_authorization.CanRead(_authorization.CurrentUser))
        {
            return Unauthorized();
        }

        try
        {
            EffectiveTheme effective = await _themes.GetEffectivePublishedAsync(themeId, cancellationToken)
                .ConfigureAwait(false);
            ThemeRevision? draft = _gate.CanEditDraft
                ? await _themes.GetDraftAsync(themeId, cancellationToken).ConfigureAwait(false)
                : null;
            return Ok(new StarterKitThemeDetailResponse
            {
                Theme = Map(effective.Leaf),
                InheritanceChain = effective.InheritanceChain.ToArray(),
                PreferredColorScheme = effective.PreferredColorScheme,
                ColorPreviews = _previews.BuildColorPreviews(effective).ToArray(),
                DraftRevisionId = draft?.RevisionId,
                Permissions = CurrentPermissions(),
            });
        }
        catch (KeyNotFoundException)
        {
            return NotFound();
        }
    }

    [HttpPost("{themeId}/draft")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(StarterKitThemeRevisionResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> SaveDraft(
        string themeId,
        [FromBody] StarterKitSaveDraftRequest request,
        CancellationToken cancellationToken)
    {
        if (!_authorization.CanEditDraft(_authorization.CurrentUser))
        {
            return Unauthorized();
        }

        try
        {
            ThemeRevision draft = await _themes.SaveDraftAsync(
                    themeId,
                    request.Configuration,
                    request.ChangeDescription,
                    _authorization.CurrentUser?.Username,
                    request.ExpectedRowVersion,
                    cancellationToken)
                .ConfigureAwait(false);
            return Ok(MapRevision(draft));
        }
        catch (UnauthorizedAccessException)
        {
            return Unauthorized();
        }
        catch (Exception ex) when (ex is InvalidOperationException or ArgumentException)
        {
            return BadRequest(new { detail = ex.Message });
        }
    }

    [HttpPost("{themeId}/publish")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(StarterKitThemeRevisionResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Publish(
        string themeId,
        [FromBody] StarterKitPublishRequest request,
        CancellationToken cancellationToken)
    {
        if (!_authorization.CanPublish(_authorization.CurrentUser))
        {
            return Unauthorized();
        }

        try
        {
            ThemeRevision published = await _themes.PublishAsync(
                    themeId,
                    request.DraftRevisionId,
                    request.ExpectedRowVersion,
                    _authorization.CurrentUser?.Username,
                    cancellationToken)
                .ConfigureAwait(false);
            return Ok(MapRevision(published));
        }
        catch (UnauthorizedAccessException)
        {
            return Unauthorized();
        }
        catch (Exception ex) when (ex is InvalidOperationException or ArgumentException)
        {
            return BadRequest(new { detail = ex.Message });
        }
    }

    [HttpPost("activate")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(StarterKitActivationResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Activate(
        [FromBody] StarterKitActivateRequest request,
        CancellationToken cancellationToken)
    {
        if (!_authorization.CanActivate(_authorization.CurrentUser))
        {
            return Unauthorized();
        }

        try
        {
            ThemeSiteScope scope = string.IsNullOrWhiteSpace(request.SiteScopeId)
                ? ThemeSiteScope.Default
                : new ThemeSiteScope(request.SiteScopeId);
            ThemeActivation activation = await _themes.ActivateAsync(
                    scope,
                    request.ThemeId,
                    request.ExpectedRowVersion,
                    _authorization.CurrentUser?.Username,
                    cancellationToken)
                .ConfigureAwait(false);
            return Ok(new StarterKitActivationResponse
            {
                SiteScopeId = activation.SiteScopeId,
                ActiveThemeId = activation.ActiveThemeId,
                PublishedRevisionId = activation.PublishedRevisionId,
                RowVersion = activation.RowVersion,
            });
        }
        catch (UnauthorizedAccessException)
        {
            return Unauthorized();
        }
        catch (Exception ex) when (ex is InvalidOperationException or KeyNotFoundException)
        {
            return BadRequest(new { detail = ex.Message });
        }
    }

    private StarterKitPermissionsResponse CurrentPermissions() =>
        new()
        {
            CanRead = _gate.CanRead,
            CanEditDraft = _gate.CanEditDraft,
            CanPublish = _gate.CanPublish,
            CanActivate = _gate.CanActivate,
            CanRollback = _gate.CanRollback,
        };

    private static StarterKitThemeSummary Map(ThemeDefinition theme) =>
        new()
        {
            Id = theme.Metadata.Id,
            Name = theme.Metadata.Name,
            Version = theme.Metadata.Version,
            Category = theme.Metadata.ResolvedCategory,
            Description = theme.Metadata.Description,
            IsBuiltIn = theme.Metadata.IsBuiltIn,
            ParentThemeId = theme.Metadata.ParentThemeId,
            AvailableColorSchemes = theme.Metadata.ResolvedAvailableColorSchemes.ToArray(),
            DefaultColorScheme = theme.Metadata.ResolvedDefaultColorScheme,
        };

    private static StarterKitThemeRevisionResponse MapRevision(ThemeRevision revision) =>
        new()
        {
            RevisionId = revision.RevisionId,
            ThemeId = revision.ThemeId,
            RevisionNumber = revision.RevisionNumber,
            State = revision.State.ToString(),
            ConfigurationHash = revision.ConfigurationHash,
            ChangeDescription = revision.ChangeDescription,
            CreatedUtc = revision.CreatedUtc,
        };
}
