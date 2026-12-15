using System.Diagnostics;
using System.Globalization;
using System.Security.Claims;
using Chalker.Web.Auth;
using Chalker.Web.Operations;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Chalker.Web.Pages;

/// <summary>An athlete describes a bug; it becomes an issue in the private feedback repository (#180).</summary>
internal sealed class BugReportModel(ChalkerSettings settings, GitHubIssues issues, TimeProvider time) : PageModel
{
    private static readonly string[] BugLabels = ["bug"];

    public const int TitleMaxLength = 100;
    public const int DescriptionMaxLength = 4000;
    private const int MetadataMaxLength = 300;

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

        var title = (Title ?? "").ReplaceLineEndings(" ").Trim();
        // A textarea posts CRLF, and the browser counts a line break as one character.
        var description = (Description ?? "").ReplaceLineEndings("\n").Trim();
        TitleRefused = title.Length is 0 or > TitleMaxLength;
        DescriptionRefused = description.Length is 0 or > DescriptionMaxLength;
        if (TitleRefused || DescriptionRefused)
        {
            return Page();
        }

        if (!await issues.Create(title, Body(description), BugLabels))
        {
            Failed = true;
            return Page();
        }

        return RedirectToPage(new { sent = true });
    }

    private string Body(string description)
    {
        // What the browser sends is shown in a code block: one line each, so none can leave the block.
        (string Name, string? Value)[] metadata =
        [
            ("Sent at (UTC)", time.GetUtcNow().UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'", CultureInfo.InvariantCulture)),
            ("Chalker version", AppVersion.Current),
            ("Athlete id", User.AthleteId()?.ToString()),
            ("Previous page", From),
            ("User agent", Request.Headers.UserAgent.ToString()),
            ("Device", Device),
            ("Server time zone", settings.TimeZone.Id),
            ("Warm-up flag", settings.WarmupEnabled ? "on" : "off"),
            ("Trace id", Activity.Current?.TraceId.ToString() ?? HttpContext.TraceIdentifier),
        ];
        var lines = string.Join('\n', metadata.Select(m => $"{m.Name}: {OneLine(m.Value, MetadataMaxLength)}"));

        return $"""
            **Reported by:** {Reporter(User)}

            ## Description

            {description}

            ## Metadata

            ~~~text
            {lines}
            ~~~
            """;
    }

    /// <summary>"Prénom NOM &lt;email&gt;", as a code span so that GitHub shows the address and no mention.</summary>
    private static string Reporter(ClaimsPrincipal user)
    {
        var given = user.FindFirst(ChalkerClaims.GivenName)?.Value;
        var family = user.FindFirst(ChalkerClaims.FamilyName)?.Value;
        var name = string.IsNullOrEmpty(given) || string.IsNullOrEmpty(family)
            ? user.Identity?.Name
            : $"{given} {family.ToUpper(CultureInfo.CurrentCulture)}";
        var email = user.FindFirst(ChalkerClaims.Email)?.Value is { Length: > 0 } address ? address : "no email address";
        return $"`{OneLine($"{name} <{email}>", MetadataMaxLength)}`";
    }

    private static string OneLine(string? text, int maxLength)
    {
        var line = string.Join(' ', (text ?? "").Replace('`', '\'').Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        return line.Length <= maxLength ? line : line[..maxLength];
    }
}
