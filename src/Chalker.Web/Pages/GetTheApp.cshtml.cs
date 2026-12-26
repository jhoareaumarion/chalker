using Chalker.Web.Security;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Chalker.Web.Pages;

/// <summary>How to get the app (#1139), for those with whom the operator spoke of it, on Android.</summary>
internal sealed class GetTheAppModel(AndroidApp app, SiteState site) : PageModel
{
    public Uri? Play { get; private set; }

    public IActionResult OnGet()
    {
        Play = app.Url;
        return site.Proposed && Play is not null ? Page() : Redirect("/");
    }
}
