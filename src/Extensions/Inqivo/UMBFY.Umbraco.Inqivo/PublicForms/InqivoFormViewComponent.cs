using Microsoft.AspNetCore.Http.Extensions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using UMBFY.Umbraco.Inqivo.Application.Submissions;

namespace UMBFY.Umbraco.Inqivo.PublicForms;

/// <summary>Embeds a current published Inqivo form into a public Umbraco page, independently of Starter Kit.</summary>
[ViewComponent(Name = "InqivoForm")]
public sealed class InqivoFormViewComponent : ViewComponent
{
    public IViewComponentResult Invoke(Guid formId, string instance = "default")
    {
        if (formId == Guid.Empty || !PublicFormTokens.IsInstance(instance))
            return Content(string.Empty);

        PublicFormView.NoStore(HttpContext.Response);
        var services = HttpContext.RequestServices;
        PublicPage? page = services.GetRequiredService<PublicPageResolver>().Resolve(HttpContext);
        if (page is null)
            return Content(string.Empty);

        PublicFormFeedback? feedback = HttpContext.Items[PublicFormFeedback.ItemKey] as PublicFormFeedback;
        if (feedback is not null && (feedback.Context.Page != page || feedback.Context.FormId != formId
            || feedback.Context.Instance != instance))
            feedback = null;

        PublicFormPublication? publication = feedback?.Success == true
            ? feedback.Publication : services.GetRequiredService<IPublicFormReader>().Read(page.Site, formId);
        if (publication is null)
            return Content(string.Empty);
        if (feedback is not null && feedback.Context.VersionId != publication.VersionId)
            feedback = null;

        string token = feedback?.Token ?? services.GetRequiredService<PublicFormTokens>()
            .Create(new(page, formId, publication.VersionId, Guid.NewGuid(), instance));
        return View("Default", new PublicFormView(publication, token, HttpContext.Request.GetEncodedPathAndQuery(), feedback));
    }
}
