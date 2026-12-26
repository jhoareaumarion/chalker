using System.Globalization;
using System.Security.Claims;
using Chalker.Web.Auth;
using Chalker.Web.Operations;
using Chalker.Web.Security;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Chalker.Web.Pages;

/// <summary>An athlete describes a bug; it becomes an issue in the private feedback repository (#180).</summary>
[Changes]
internal sealed class BugReportModel(ChalkerSettings settings, GitHubIssues issues, TimeProvider time) : PageModel
{
    public const int TitleMaxLength = BugReports.TitleMaxLength;
    public const int DescriptionMaxLength = BugReports.DescriptionMaxLength;

    [BindProperty]
    public string? Title { get; set; }

    [BindProperty]
    public string? Description { get; set; }

    /// <summary>The page seen before the report, and the device: chalker.js fills both in.</summary>
    [BindProperty]
    public string? From { get; set; }

    [BindProperty]
    public string? Device { get; set; }

    [BindProperty(SupportsGet = true)]
    public bool Sent { get; set; }

    public bool Failed { get; private set; }

    public bool TitleRefused { get; private set; }

    public bool DescriptionRefused { get; private set; }

    public IActionResult OnGet()
    {
        if (settings.BugReport is null)
        {
            return NotFound();
        }

        // A session opened before Chalker asked for the address: sign in again, silently while Keycloak's session lasts.
        return User.HasClaim(c => c.Type == ChalkerClaims.Email)
            ? Page()
            : Challenge(new AuthenticationProperties { RedirectUri = "/bug-report" });
    }

    public async Task<IActionResult> OnPostAsync()
    {
        if (settings.BugReport is null)
        {
            return NotFound();
        }

        var title = BugReports.Title(Title);
        var description = BugReports.Description(Description);
        TitleRefused = BugReports.IsTitleRefused(title);
        DescriptionRefused = BugReports.IsDescriptionRefused(description);
        if (TitleRefused || DescriptionRefused)
        {
            return Page();
        }

        // What the browser sends is shown in a code block, one line each.
        (string Name, string? Value)[] metadata =
        [
            ("Sent at (UTC)", BugReports.SentAt(time)),
            ("Chalker version", AppVersion.Current),
            ("Athlete id", User.AthleteId()?.ToString()),
            ("Previous page", From),
            ("User agent", Request.Headers.UserAgent.ToString()),
            ("Device", Device),
            ("Server time zone", settings.TimeZone.Id),
            ("Warm-up flag", settings.WarmupEnabled ? "on" : "off"),
            ("Trace id", BugReports.TraceId(HttpContext)),
        ];
        if (!await BugReports.Create(issues, title, description, Reporter(User), metadata))
        {
            Failed = true;
            return Page();
        }

        return RedirectToPage(new { sent = true });
    }

    /// <summary>"Prénom NOM &lt;email&gt;".</summary>
    private static string Reporter(ClaimsPrincipal user)
    {
        var given = user.FindFirst(ChalkerClaims.GivenName)?.Value;
        var family = user.FindFirst(ChalkerClaims.FamilyName)?.Value;
        var name = string.IsNullOrEmpty(given) || string.IsNullOrEmpty(family)
            ? user.Identity?.Name
            : $"{given} {family.ToUpper(CultureInfo.CurrentCulture)}";
        var email = user.FindFirst(ChalkerClaims.Email)?.Value is { Length: > 0 } address ? address : "no email address";
        return $"{name} <{email}>";
    }
}
