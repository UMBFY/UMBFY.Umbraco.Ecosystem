using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewEngines;
using Microsoft.Extensions.Logging;
using Umbraco.Cms.Core.Web;
using Umbraco.Cms.Web.Common.Controllers;

namespace UMBFY.Umbraco.StarterKit.SiteBuilder.Web;

/// <summary>Packaged view paths for Site Builder pages.</summary>
public static class UmbfyViews
{
    public const string Page = "~/Views/Umbfy/Page.cshtml";
    public const string Layout = "~/Views/Umbfy/Layout.cshtml";
}

/// <summary>
/// Renders UMBFY pages without requiring Umbraco template records (route hijacking by
/// document type alias). If a site assigns its own template to the document type, that
/// template wins — so agencies can take over page markup at any time.
/// </summary>
public abstract class UmbfyPageControllerBase : RenderController
{
    private readonly ICompositeViewEngine _viewEngine;

    protected UmbfyPageControllerBase(
        ILogger<RenderController> logger,
        ICompositeViewEngine compositeViewEngine,
        IUmbracoContextAccessor umbracoContextAccessor)
        : base(logger, compositeViewEngine, umbracoContextAccessor)
    {
        _viewEngine = compositeViewEngine;
    }

    public override IActionResult Index()
    {
        string? template = UmbracoRouteValues.TemplateName;
        if (!string.IsNullOrWhiteSpace(template) &&
            _viewEngine.FindView(ControllerContext, template, isMainPage: false).Success)
        {
            return CurrentTemplate(CurrentPage);
        }

        return View(UmbfyViews.Page, CurrentPage);
    }
}

/// <summary>Route hijack for <c>umbfyHome</c>.</summary>
public sealed class UmbfyHomeController : UmbfyPageControllerBase
{
    public UmbfyHomeController(
        ILogger<RenderController> logger,
        ICompositeViewEngine compositeViewEngine,
        IUmbracoContextAccessor umbracoContextAccessor)
        : base(logger, compositeViewEngine, umbracoContextAccessor)
    {
    }
}

/// <summary>Route hijack for <c>umbfyPage</c>.</summary>
public sealed class UmbfyPageController : UmbfyPageControllerBase
{
    public UmbfyPageController(
        ILogger<RenderController> logger,
        ICompositeViewEngine compositeViewEngine,
        IUmbracoContextAccessor umbracoContextAccessor)
        : base(logger, compositeViewEngine, umbracoContextAccessor)
    {
    }
}
