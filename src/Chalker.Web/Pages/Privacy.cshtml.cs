using Chalker.Web.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Chalker.Web.Pages;

/// <summary>
/// What Chalker keeps and why (#944). Public, fixed text, no data of anyone. The text describes the app as it is: it
/// changes with what it describes, and <see cref="LastChanged"/> with it.
/// </summary>
[AllowAnonymous]
[IgnoreAntiforgeryToken]
[AlwaysOpen]
internal sealed class PrivacyModel : PageModel
{
    /// <summary>The day the text last changed, shown at the top of the page.</summary>
    public static readonly DateOnly LastChanged = new(2026, 12, 26);
}
