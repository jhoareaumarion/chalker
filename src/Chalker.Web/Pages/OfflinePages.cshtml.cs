using Chalker.Domain;
using Chalker.Web.Auth;
using Chalker.Web.Data;
using Chalker.Web.Pages.Sessions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace Chalker.Web.Pages;

/// <summary>
/// The pages the service worker copies to the phone, so that they open without a network even when they were never
/// opened there (#193, #194, ADR 0025).
/// </summary>
internal sealed class OfflinePagesModel(ChalkerDbContext db, SkillCatalogue skills, Clock clock) : PageModel
{
    /// <summary>How far back the sessions list of the copy goes.</summary>
    public const int Months = 3;

    /// <summary>A page to fetch at <paramref name="Url"/> and to answer with at the path <paramref name="As"/>.</summary>
    public sealed record Entry(string Url, string As);

    public async Task<IActionResult> OnGetAsync()
    {
        var today = await clock.Today();
        var since = today.AddMonths(-Months);
        // The list runs from the latest date down, so it holds every session since that day, the planned ones too.
        var sessions = await db.Sessions.CountAsync(s => s.PerformedOn >= since);
        var shown = Math.Max(Pages.Sessions.IndexModel.Pages(sessions), Pages.Sessions.IndexModel.PageSize);
        var lifts = await db.RepMaxRecords.Select(r => r.MovementId).Distinct().ToListAsync();

        // A plan that can be run today can be run without a network (#269).
        var runs = await db.Sessions.Where(s => s.IsPlanned && s.PerformedOn <= today && s.PerformedOn >= since).Select(s => s.Id).ToListAsync();

        List<Entry> pages =
        [
            Same("/"),
            Same("/outbox"),
            Same("/sessions/new"),
            new($"/sessions?shown={shown}", "/sessions"),
            Same("/prs"),
            Same("/prs/new"),
            Same("/lifts"),
            .. runs.Select(id => Same($"/sessions/{id}/run")),
            .. lifts.Select(id => Same($"/lifts/{id}")),
            Same("/skills"),
            Same("/skills/tree/all"),
            .. skills.Families.Select(f => Same($"/skills/tree/{f.Key}")),
            .. skills.All.Select(s => Same($"/skills/{s.Key}")),
        ];
        return new JsonResult(new { athlete = User.AthleteId(), pages });
    }

    private static Entry Same(string path) => new(path, path);
}
