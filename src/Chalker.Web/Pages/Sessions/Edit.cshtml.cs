using Chalker.Web.Operations;
using Chalker.Domain;
using Chalker.Web.Data;
using Chalker.Web.Security;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Chalker.Web.Pages.Sessions;

/// <summary>
/// One of my sessions on its own page (#34, #211): every field of the session and its parts, under the rules of
/// creation. "Précédent" and saving lead to the list at that session. On the day of a plan and after it, saving
/// validates the plan (#204). The page holds the steps (ADR 0054), or the long form when it is asked for, without script,
/// and for a movement no longer in the catalogue. Another athlete's session is not found (ADR 0005).
/// </summary>
[Changes(ShowsKeptEntries = true)]
internal sealed class EditModel(ChalkerDbContext db, Clock clock, MovementCatalogue catalogue, TimeProvider time, DataRequests dataRequests, MovementAliases aliases, Microsoft.Extensions.Localization.IStringLocalizer<Resources.Common> common, PartText text) : StepsFormModel(db, clock, catalogue, time, dataRequests, aliases)
{
    /// <summary>The session edited is a plan whose day has come: saving it marks it done (#204).</summary>
    private bool _validating;

    /// <summary>The page opens on the date and the score, then the RPE, and not on the parts (#768).</summary>
    public bool Validating => _validating;

    private bool _planning;

    public override bool Planning => _planning;

    /// <summary>A plan being validated can instead be moved to later; a done session never becomes a plan.</summary>
    public override bool CanPlan => _validating;

    public override (string Heading, string Submit) Texts => _validating ? ("Validate.Title", "Validate.Submit")
        : _planning ? ("Edit.Title.Plan", "Edit.Submit")
        : ("Edit.Title", "Edit.Submit");

    private Guid _id;

    public override Guid? SessionId => _id;

    /// <summary>The minutes typed on the page of the duration (#906); empty when the athlete did not correct it.</summary>
    [BindProperty]
    public string? DurationMinutes { get; set; }

    /// <summary>The card « Durée de la séance » of a done session (#906).</summary>
    public DurationCard? Duration { get; private set; }

    /// <summary>The session's page.</summary>
    public string BackUrl { get; private set; } = "/sessions";

    public override string FormBackUrl => BackUrl;

    /// <summary>Where both forms post, whatever the address they were opened at.</summary>
    public string Address => $"/sessions/{_id}/edit";

    /// <summary>What ends the address of a plan whose day has come when its parts are to be corrected first (#768).</summary>
    public const string PartsAnchor = "#parties";

    public string FullUrl => $"{Address}?form=full";

    /// <summary>The long form is shown, not the steps.</summary>
    public bool Full { get; private set; }

    /// <summary>The name of the session, as its page says it.</summary>
    public string Heading { get; private set; } = "";

    /// <summary>The session as saved, for the script; null when the steps cannot show it.</summary>
    public string? SessionJson { get; private set; }

    public async Task<IActionResult> OnGetAsync(Guid id, string? form = null)
    {
        if (await Find(id) is not { } session)
        {
            return NotFound();
        }

        await Open(session);
        Version = EntryVersion.Of(session.UpdatedAt);
        Date = session.PerformedOn.ToDateTime(session.PerformedAt);
        Notes = session.Notes;
        Rpe = session.Rpe;
        Parts = [.. session.Parts.OrderBy(p => p.Position).Select(PartForm.From)];
        FillLines();
        await ShowSteps(session);
        Full = form == "full" || SessionJson is null;
        return Page();
    }

    public async Task<IActionResult> OnPostAsync(Guid id)
    {
        if (await Find(id) is not { } session)
        {
            return NotFound();
        }

        await Open(session);
        // The answer to a refused post is the form it came from.
        Full = Steps is null;
        if (await Submit() is not { } input)
        {
            return await Again(session);
        }

        if (EntryVersion.Changed(Version, session.UpdatedAt))
        {
            (Conflict, Version) = (common["Conflict.Saved", SessionSummary.Of(session, common, text)], EntryVersion.Of(session.UpdatedAt));
            return EntryVersion.IsReplay(Request) ? EntryVersion.Conflict(Conflict, nameof(Version), Version) : await Again(session);
        }

        session.Replace(input, Now);
        if (!session.IsPlanned && int.TryParse(DurationMinutes?.Trim(), System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var typed) && typed is >= DurationModel.Least and <= DurationModel.Most)
        {
            session.TypeDuration(typed * 60, Now);
        }

        var recorded = await PrRecorder.Apply(Db, session, Now);
        await Db.SaveChangesAsync();
        PrRecorder.Tell(TempData, recorded, Request);
        PrRecorder.TellToTry(TempData, Request, session);
        return ShowSession(session);
    }

    private async Task<IActionResult> Again(Session session)
    {
        if (!Full)
        {
            await ShowSteps(session);
        }

        return Page();
    }

    /// <summary>What the steps need of the session, with the 1RMs of its date (ADR 0020).</summary>
    private async Task ShowSteps(Session session)
    {
        await LoadMaxes(session.PerformedOn);
        // No offer of the watch's value here: « Prendre » is on « Noter l'effort ».
        Duration = session.IsPlanned ? null : (await DurationCard.Of(Db, session, null)) with { WatchSeconds = null };
        Heading = string.Join(" + ", text.Names(session.PlannedSkills, await Db.PlannedLiftNames(session.PlannedLifts), session.Parts.OrderBy(p => p.Position), p => text.Title(p)));
        SessionJson = SessionSteps.Of(session, Choices, lift => (MaxOf(lift), IsEstimated(lift)), part => text.BenchmarkOf(part) is { } of ? text.BenchmarkName(of.Benchmark, of.Version) : null) is { } parts
            ? System.Text.Json.JsonSerializer.Serialize(new { parts, date = session.PerformedOn.ToDateTime(session.PerformedAt).ToString("yyyy-MM-ddTHH:mm", System.Globalization.CultureInfo.InvariantCulture), rpe = session.Rpe?.ToString(System.Globalization.CultureInfo.InvariantCulture), notes = session.Notes ?? "" }, System.Text.Json.JsonSerializerOptions.Web)
            : null;
    }

    /// <summary>Before its day a plan stays one; from that day on, saving validates it.</summary>
    private async Task Open(Session session)
    {
        _id = session.Id;
        RenfoName = text.RenfoName(session.PlannedSkills, await Db.PlannedLiftNames(session.PlannedLifts));
        await Prepare();
        _validating = session.IsPlanned && session.PerformedOn <= Today;
        _planning = session.IsPlanned && !_validating;
        BackUrl = IndexModel.PageUrl(session.Id);
    }

    private Task<Session?> Find(Guid id) => FindWithParts(id);
}
