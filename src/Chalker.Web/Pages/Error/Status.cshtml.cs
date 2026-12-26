using Chalker.Web.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Chalker.Web.Pages.Error;

/// <summary>
/// The page behind every error status (public, fixed text, no data). Reached directly or by
/// re-execution from the status-code and exception handlers, whatever the original method.
/// </summary>
[AllowAnonymous]
[IgnoreAntiforgeryToken]
[AlwaysOpen]
internal sealed class StatusModel : PageModel
{
    private static readonly int[] WithOwnText = [400, 403, 404, 405, 429, 500];

    public int Status { get; private set; }

    /// <summary>The status whose text is shown: its own, or the closest generic one.</summary>
    public int TextCode { get; private set; }

    public void OnGet(int status) => Set(status);

    public void OnPost(int status) => Set(status);

    private void Set(int status)
    {
        Status = status;
        TextCode = WithOwnText.Contains(status) ? status : status >= 500 ? 500 : 400;
        Response.StatusCode = status;
    }
}
