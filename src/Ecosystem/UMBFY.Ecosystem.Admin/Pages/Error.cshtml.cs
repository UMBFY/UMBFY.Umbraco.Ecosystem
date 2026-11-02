using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace UMBFY.Ecosystem.Admin.Pages;

[AllowAnonymous]
public class ErrorModel : PageModel
{
    public void OnGet()
    {
    }
}
