using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Chalker.Web.Pages.Profile;

/// <summary>
/// The detail page of Withings is gone (#854): the apps are rows of Profil. Its address, which may be bookmarked, lands
/// on Profil.
/// </summary>
internal sealed class WithingsModel : PageModel
{
    public IActionResult OnGet() => Redirect("/profile");
}
