using Chalker.Domain;
using Chalker.Web.Auth;
using Chalker.Web.Data;
using Chalker.Web.Pages.Sessions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using Chalker.Web.Operations;
using Chalker.Web.Security;

namespace Chalker.Web.Pages;

/// <summary>
/// The pages the service worker copies to the phone, so that they open without a network even when they were never
/// opened there (#193, #194, ADR 0025).
/// </summary>
[AlwaysOpen]
internal sealed class OfflinePagesModel(ChalkerDbContext db, SkillCatalogue skills, Clock clock, SiteState site) : PageModel
{
    /// <summary>How far back the sessions list of the copy goes.</summary>
    public const int Months = 3;

    /// <summary>
    /// A page to fetch at <paramref name="Url"/> and to answer with at the path <paramref name="As"/>. With a
    /// <paramref name="Version"/>, it is fetched again only once that changes.
    /// </summary>
    public sealed record Entry(string Url, string As, string? Version = null);

    public async Task<IActionResult> OnGetAsync()
    {
        // #1139: nothing of a logbook that is not here, and the browser erases the copies that are not listed.
        if (site.Gone)
        {
            return new JsonResult(new { athlete = User.AthleteId(), pages = Array.Empty<Entry>() });
        }

        var today = await clock.Today();
        var since = today.AddMonths(-Months);
        // The list runs from the latest date down, so it holds every session since that day, the planned ones too.
        var sessions = await db.Sessions.CountAsync(s => s.PerformedOn >= since);
        var shown = Math.Max(Pages.Sessions.IndexModel.Pages(sessions), Pages.Sessions.IndexModel.PageSize);
        var lifts = await db.RepMaxRecords.Select(r => r.MovementId).Distinct().ToListAsync();

        // A plan that can be run today can be run without a network (#269).
        var runs = await db.Sessions.Where(s => s.IsPlanned && s.PerformedOn <= today && s.PerformedOn >= since).Select(s => new { s.Id, s.PerformedOn }).ToListAsync();

        // What corrects or deletes an entry (#200): the sessions of the list, every record and achievement.
        var edited = await db.Sessions.Where(s => s.PerformedOn >= since).Select(s => new { s.Id, s.UpdatedAt }).ToListAsync();
        // A rating made from a card without a network is corrected on its own page (#391).
        var yesterday = today.AddDays(-1);
        var rated = await db.Sessions.Where(s => !s.IsPlanned && s.Rpe == null && s.PerformedOn >= yesterday && s.PerformedOn <= today).Select(s => new { s.Id, s.UpdatedAt }).ToListAsync();
        var records = await db.RepMaxRecords.Select(r => new { r.Id, r.UpdatedAt }).ToListAsync();
        var recordsVersion = $"{records.Count}.{(records.Count == 0 ? "" : EntryVersion.Of(records.Max(r => r.UpdatedAt)))}";
        var achievements = await db.SkillAchievements.Select(a => new { a.SkillKey, a.UpdatedAt }).ToListAsync();

        // The copy of a page that can be read, made before the site was read only, has buttons that write.
        var read = AppVersion.Current + (site.ReadOnly ? ".read" : "");
        // In the order they are copied, one after the other: the forms come early, for whoever loses the network soon after.
        List<Entry> pages =
        [
            Same("/"),
            Same("/outbox"),
            .. Forms(
                Same("/sessions/new"),
                Same("/sessions/new/steps"),
                // An entry of it that waits on the phone is corrected there.
                Same(Pages.Sessions.FilledModel.Path),
                Same("/sessions/choose"),
                Same("/sessions/choose/wod")),
            new($"/sessions?shown={shown}", "/sessions"),
            Same("/prs"),
            .. Forms(
                Same("/prs/new"),
                // Where « Prévoir » leads without the script (ADR 0063).
                Same("/prs/plan")),
            Same("/lifts"),
            .. Forms([.. runs.Select(run => Same($"/sessions/{run.Id}/run"))]),
            // A plan of today can be adjusted before its run (#909): each adjustment is a page of its own.
            .. Forms([.. runs.Where(run => run.PerformedOn == today)
                .SelectMany(run => Adjustments.Select(kind => Same($"/sessions/{run.Id}/run?adjust={RunModel.Code(kind)}")))]),
            .. lifts.Select(id => Same($"/lifts/{id}")),
            Same("/skills"),
            Same("/skills/tree/all"),
            .. skills.Skillsets.Select(f => Same($"/skills/tree/{f.Key}")),
            .. skills.All.Select(s => Same($"/skills/{s.Key}")),
            // The page of a session shows its 1RM pills, which a new record changes (#558).
            .. edited.Select(s => new Entry($"/sessions/{s.Id}", $"/sessions/{s.Id}", $"{read}.{EntryVersion.Of(s.UpdatedAt)}.{recordsVersion}")),
            .. Forms([.. edited.SelectMany(s => Changing($"/sessions/{s.Id}", s.UpdatedAt, "edit", "delete"))]),
            .. Forms([.. rated.SelectMany(s => Changing($"/sessions/{s.Id}", s.UpdatedAt, "rpe"))]),
            .. Forms([.. records.SelectMany(r => Changing($"/prs/{r.Id}", r.UpdatedAt, "edit", "delete"))]),
            .. Forms([.. achievements.SelectMany(a => Changing($"/skills/{a.SkillKey}", a.UpdatedAt, "edit", "remove"))]),
        ];
        return new JsonResult(new { athlete = User.AthleteId(), pages });
    }

    /// <summary>The pages that change something: none while the site is read only (#1139).</summary>
    private Entry[] Forms(params Entry[] pages) => site.ReadOnly ? [] : pages;

    private static readonly NightSuggestion[] Adjustments = [NightSuggestion.Lighten, NightSuggestion.Recover, NightSuggestion.LightenWod];

    private static Entry Same(string path) => new(path, path);

    // A release changes the markup, so its version is part of theirs.
    private static IEnumerable<Entry> Changing(string entry, DateTimeOffset updatedAt, params string[] pages) =>
        pages.Select(page => new Entry($"{entry}/{page}", $"{entry}/{page}", $"{AppVersion.Current}.{EntryVersion.Of(updatedAt)}"));
}
