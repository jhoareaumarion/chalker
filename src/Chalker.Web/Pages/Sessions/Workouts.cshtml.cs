using Chalker.Domain;
using Chalker.Web.Auth;
using Chalker.Web.Data;
using Chalker.Web.Operations;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;

namespace Chalker.Web.Pages.Sessions;

/// <summary>
/// Associating a watch's workout with a done session, and undoing it (#902, ADR 0061 section 4). The page lists the
/// workouts linked to no session of the last 30 days. Opened from a session (<c>?session=</c>), one is chosen to link to
/// it; a cardio workout can also become a session of its own. The proposal of a session's card and page posts here too.
/// Every action is a form: nothing is linked without the athlete. Without a watch app connected, none of it is offered,
/// but a linked workout can still be dissociated. Another athlete's workout or session is not found (ADR 0005).
/// </summary>
internal sealed class WorkoutsModel(ChalkerDbContext db, Clock clock, TimeProvider time, IStringLocalizer<Resources.Sessions> text, PartText partText) : PageModel
{
    /// <summary>Where the card's and the page's forms come back to: the list at the card, the home page, or the session's page.</summary>
    public const string FromList = "list", FromHome = "home";

    /// <summary>The watch app connected, which names the page.</summary>
    public ConnectedWatches Watch { get; private set; } = null!;

    /// <summary>The session the list was opened from; null when opened by itself.</summary>
    public Session? Session { get; private set; }

    /// <summary>« Force 15′ + AMRAP 14′ »: the session's name.</summary>
    public string? SessionName { get; private set; }

    public IReadOnlyList<WorkoutView> Workouts { get; private set; } = [];

    public string BackUrl => Session is null ? "/sessions" : IndexModel.PageUrl(Session.Id);

    public async Task<IActionResult> OnGetAsync(Guid? session)
    {
        if (await db.ConnectedWatch(User.AthleteId()!.Value) is not { } watch)
        {
            return NotFound();
        }

        Watch = watch;
        if (session is { } id)
        {
            Session = await IndexModel.WithParts(db.Sessions.AsNoTracking()).SingleOrDefaultAsync(s => s.Id == id && !s.IsPlanned);
            if (Session is null)
            {
                return NotFound();
            }

            if (await db.Workouts.AnyAsync(w => w.SessionId == id))
            {
                return Redirect(IndexModel.PageUrl(id) + "#effort");
            }

            SessionName = string.Join(" + ", partText.Names(Session.PlannedSkills, [], [.. Session.Parts.OrderBy(p => p.Position)], partText.Title));
        }

        var zone = await clock.Zone();
        Workouts = [.. (await db.UnlinkedWorkouts(time.GetUtcNow())).Select(w => WorkoutView.Of(w, zone, text))];
        return Page();
    }

    /// <summary>« Associer »: the workout to the done session, when neither is linked yet. Nothing else changes in the session.</summary>
    public async Task<IActionResult> OnPostLinkAsync(Guid workout, Guid session, string? from)
    {
        var (found, chosen) = (await FindWorkout(workout), await FindSession(session));
        if (found is null || chosen is null)
        {
            return NotFound();
        }

        if (!await db.Workouts.AnyAsync(w => w.SessionId == session) && found.Link(session))
        {
            await db.SaveChangesAsync();
        }

        return await Back(chosen, from);
    }

    /// <summary>« Ignorer »: the proposal is not made again to that session; the workout stays in the list.</summary>
    public async Task<IActionResult> OnPostIgnoreAsync(Guid workout, Guid session, string? from)
    {
        var (found, chosen) = (await FindWorkout(workout), await FindSession(session));
        if (found is null || chosen is null)
        {
            return NotFound();
        }

        found.Dismiss(session);
        await db.SaveChangesAsync();
        return await Back(chosen, from);
    }

    /// <summary>« Dissocier »: deletes nothing, also after the watch app was disconnected (ADR 0061 section 2).</summary>
    public async Task<IActionResult> OnPostUnlinkAsync(Guid session)
    {
        if (await FindSession(session) is not { } chosen)
        {
            return NotFound();
        }

        if (await db.Workouts.SingleOrDefaultAsync(w => w.SessionId == session) is { } linked && linked.Unlink())
        {
            await db.SaveChangesAsync();
            TempData["WorkoutUnlinked"] = WearableApp.Find(linked.Provider)?.Name ?? linked.Provider;
        }

        return await Back(chosen, null);
    }

    /// <summary>
    /// « Créer une séance » from a cardio workout: a done session at its start, in the athlete's zone, with one Free-form
    /// part naming the sport and the distance, linked to it; then the rating, asked as at the end of a run.
    /// </summary>
    public async Task<IActionResult> OnPostCreateAsync(Guid workout)
    {
        if (await FindWorkout(workout) is not { IsCardio: true } found)
        {
            return NotFound();
        }

        if (found.SessionId is not null)
        {
            return Redirect(IndexModel.PageUrl(found.SessionId.Value));
        }

        var view = WorkoutView.Of(found, await clock.Zone(), text);
        var description = view.Distance is { } distance ? text["Watch.Created", view.Sport, distance].Value : view.Sport;
        var start = view.Start;
        var input = new SessionInput.Valid(DateOnly.FromDateTime(start), new TimeOnly(start.Hour, start.Minute), null, [new FreeFormPart(description)]);
        var created = Session.Create(input, time.GetUtcNow());
        found.Link(created.Id);
        db.Sessions.Add(created);
        await db.SaveChangesAsync();
        return Redirect($"/sessions/{created.Id}/rpe");
    }

    /// <summary>One of the athlete's workouts, offered only with a watch app connected.</summary>
    private async Task<Workout?> FindWorkout(Guid id) =>
        await db.ConnectedWatch(User.AthleteId()!.Value) is null ? null : await db.Workouts.SingleOrDefaultAsync(w => w.Id == id);

    private Task<Session?> FindSession(Guid id) => db.Sessions.AsNoTracking().SingleOrDefaultAsync(s => s.Id == id && !s.IsPlanned);

    private async Task<IActionResult> Back(Session session, string? from) => from switch
    {
        FromHome => Redirect("/"),
        FromList => Redirect(await IndexModel.CardUrl(db, session)),
        _ => Redirect(IndexModel.PageUrl(session.Id) + "#effort"),
    };
}
