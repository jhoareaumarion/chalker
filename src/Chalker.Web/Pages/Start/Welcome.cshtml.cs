using Chalker.Web.Security;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Chalker.Web.Pages.Start;

/// <summary>
/// The welcome page of the first arrival (#511): shown once, right after the sign-in that creates the athlete, before
/// step 1 (« Ton profil »). It is not a step and stores nothing.
/// </summary>
[Changes]
internal sealed class WelcomeModel : PageModel;
