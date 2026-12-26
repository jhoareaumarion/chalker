using Chalker.Web.Security;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Chalker.Web.Pages;

/// <summary>The whole site of an athlete whose logbook is only in the app (#1139): deleted here, or never here.</summary>
[AlwaysOpen]
internal sealed class InTheAppModel(SiteState site) : PageModel
{
    public IActionResult OnGet() => site.Gone ? Page() : Redirect("/");
}
