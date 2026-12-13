using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Chalker.Web.Pages;

/// <summary>Shown by the service worker without a network. Public, fixed text: it is kept on the phone (#191).</summary>
[AllowAnonymous]
[IgnoreAntiforgeryToken]
internal sealed class OfflineModel : PageModel;
