using Chalker.Web.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Chalker.Web.Pages.Profile;

/// <summary>Where Keycloak's sign-out returns after a reset (#554). Public, fixed text: the athlete no longer exists.</summary>
[AllowAnonymous]
[IgnoreAntiforgeryToken]
[AlwaysOpen]
internal sealed class ResetDoneModel : PageModel;
