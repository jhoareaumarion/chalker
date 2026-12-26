using System.Globalization;
using Chalker.Domain;
using Chalker.Web.Data;
using Chalker.Web.Operations;
using Chalker.Web.Security;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;

namespace Chalker.Web.Pages.Sessions;

/// <summary>
/// A planned session done step by step (#265, ADR 0032): every step is rendered, and /assets/run.js shows one at a
/// time. Another athlete's session is not found (ADR 0005). A done session, or one of a later day, is not run.
/// </summary>
[Changes(ShowsKeptEntries = true)]
internal sealed class RunModel(
    ChalkerDbContext db,
    Clock clock,
    TimeProvider time,
    CurrentAthlete athlete,
    PushSender sender,
    MovementCatalogue catalogue,
    SkillCatalogue skills,
    PartText partText,
    WatchCheck check,
    IStringLocalizer<Resources.Sessions> text) : PageModel
{
    /// <summary>A part with its steps and the letter it goes by in the row of parts; null for a warm-up.</summary>
    public sealed record Block(SessionPart Part, char? Letter, IReadOnlyList<RunStep> Steps, IReadOnlyList<Equipment> Equipment);

    /// <summary>One done step as the script posts it: numbers with a point, whatever the culture.</summary>
    public sealed class StepResult
    {
        public int Step { get; set; }

        public string? Reps { get; set; }

        public string? Load { get; set; }

        /// <summary>The seconds a loaded hold was held, when the page timed it (#358).</summary>
        public string? Seconds { get; set; }

        /// <summary>A Force set the athlete said failed (#570).</summary>
        public bool Failed { get; set; }

        /// <summary>A set added after a failed attempt: <see cref="Step"/> is the step it follows (#570).</summary>
        public bool Extra { get; set; }

        /// <summary>The reps the athlete said they had left after a set of the first-PR search, 0 to 5 (#571).</summary>
        public string? Reserve { get; set; }

        /// <summary>The movement of its ladder the set was done with instead of the planned one (#305).</summary>
        public string? Movement { get; set; }
    }

    /// <summary>
    /// The score of a WOD part as the end of the run posts it (ADR 0049), keyed by the part's position, in the words of
    /// the session form: checked by <see cref="SessionInput.Score"/>.
    /// </summary>
    public sealed class ScoreInput
    {
        public string? Rounds { get; set; }

        public string? ExtraReps { get; set; }

        /// <summary>"partial" or "full", the bar of an AMRAP's last round (#521).</summary>
        public string? LastRoundState { get; set; }

        /// <summary>What was done of each line in an AMRAP's last round, in line order.</summary>
        public List<string?> LastRound { get; set; } = [];

        /// <summary>"finished" or "capped".</summary>
        public string? Outcome { get; set; }

        public string? TimeMin { get; set; }

        public string? TimeSec { get; set; }

        /// <summary>The reps left to do at the cap (#749).</summary>
        public string? RepsMissing { get; set; }

        /// <summary>The reps done at the cap, posted by a page, or waiting on a phone, from before ADR 0053.</summary>
        public string? RepsAtCap { get; set; }

        public string? TotalReps { get; set; }

        internal PartFields Fields() => new(
            null,
            null,
            Rounds: Rounds,
            ExtraReps: ExtraReps,
            Outcome: Outcome switch { "finished" => ForTimeOutcome.Finished, "capped" => ForTimeOutcome.Capped, _ => null },
            TimeMinutes: TimeMin,
            TimeSeconds: TimeSec,
            RepsMissing: RepsMissing,
            RepsAtCap: RepsAtCap,
            TotalReps: TotalReps,
            FullRound: LastRoundState switch { "full" => true, "partial" => false, _ => null },
            Movements: [.. LastRound.Select(done => new LineFields(Guid.Empty, LastRound: done))]);
    }

    /// <summary>A tile of an AMRAP's last round (#521): the line's movement and what it counts in one round.</summary>
    public sealed record Tile(string Name, int Count, QuantityUnit? Unit);

    /// <summary>
    /// A WOD part of the run (ADR 0049), at <see cref="Index"/> among <see cref="Blocks"/>, with what its score asks: the
    /// tiles of an AMRAP's last round, and the sum of its sets an EMOM's result starts with (0 for a benchmark, #601).
    /// </summary>
    public sealed record Wod(Block Block, int Index, IReadOnlyList<Tile> Tiles, int Sum, int? SetRounds);

    public Session Session { get; private set; } = null!;

    /// <summary>The WOD parts, whose score the end of the run asks.</summary>
    public IReadOnlyList<Wod> Wods { get; private set; } = [];

    /// <summary>What the server refused in the scores posted, one sentence each: "AMRAP A : Indique ton temps."</summary>
    public IReadOnlyList<string> ScoreProblems { get; private set; } = [];

    /// <summary>The names of the lifts the session was planned for (ADR 0046), which name it.</summary>
    public IReadOnlyList<string> PlannedLifts { get; private set; } = [];

    /// <summary>Why the last validation saved nothing: the key of a resource.</summary>
    public string? Problem { get; private set; }

    public IReadOnlyList<Block> Blocks { get; private set; } = [];

    public string BackUrl { get; private set; } = "/sessions";

    /// <summary>What to gather before a Renfo (#295).</summary>
    public IReadOnlyList<Equipment> Equipment { get; private set; } = [];

    /// <summary>The athlete's usual bar (#333): the one the run starts with.</summary>
    public short BarKg { get; private set; }

    /// <summary>The bars a run can be done with (#340), the lightest first.</summary>
    public static IReadOnlyList<short> Bars { get; } = [.. Athlete.Bars.Order()];

    /// <summary>For each bar, the fewest plates a side that make every barbell load of the session (#333, #340).</summary>
    public IReadOnlyDictionary<short, IReadOnlyList<decimal>> Plates { get; private set; } = new Dictionary<short, IReadOnlyList<decimal>>();

    /// <summary>
    /// For a work set of 3 of a first-PR search (#571), the kg to add after it for 0 to 5 reps in reserve, comma separated,
    /// 0 where the search stops; null for any other step. The script holds no rule of its own.
    /// </summary>
    public string? SearchAdds(RunStep step)
    {
        if (step.Part is not StrengthPart { FirstPrSearch: true } || step.Force is not { IsWarmup: false, Reps: FirstPrSearch.Reps, Lift: { } lift }
            || catalogue.Find(lift.NameKey) is not { } seed)
        {
            return null;
        }

        var lower = FirstPrSearch.LowerBody(seed);
        return string.Join(',', Enumerable.Range(0, FirstPrSearch.MaxReserve + 1).Select(r => FirstPrSearch.Add(lower, r).ToString("0.##", CultureInfo.InvariantCulture)));
    }

    /// <summary>The rest in seconds after a set of the search, for 0 to 5 reps in reserve, comma separated.</summary>
    public static string SearchRests { get; } = string.Join(',', Enumerable.Range(0, FirstPrSearch.MaxReserve + 1).Select(FirstPrSearch.RestSeconds));

    public bool UsesBar(RunStep step) => SessionEquipment.UsesBar(step, catalogue);

    /// <summary>The loads these steps put on a barbell (#333).</summary>
    public IEnumerable<decimal> BarbellLoads(IEnumerable<RunStep> steps) =>
        steps.Where(UsesBar).Select(s => s.LoadKg).OfType<decimal>().Where(kg => kg > 0).Distinct().Order();

    /// <summary>By movement name key, the skill skillset it is coloured with (#298).</summary>
    public IReadOnlyDictionary<string, string> Skillsets { get; private set; } = new Dictionary<string, string>();

    /// <summary>The watch app connected (#903): with one, the summary offers to search the run's workout; null without.</summary>
    public ConnectedWatches? Watch { get; private set; }

    /// <summary>The athlete's get-ready countdown (#267).</summary>
    public short Countdown { get; private set; }

    /// <summary>
    /// What the nights say before a plan of today (#909, #961, ADR 0061 section 5), shown in the card « Avant ta séance »
    /// whatever they suggest; null before the bands are active, or for a session that is not today's.
    /// </summary>
    public NightReading? Nights { get; private set; }

    /// <summary>How many nights are still needed before the bands are active (#961); null when there is no night at all, or the bands are active.</summary>
    public NightWait? Waiting { get; private set; }

    /// <summary>The nights suggest an adjustment that is not applied: the card offers it as the main button.</summary>
    public bool Suggests => Applied is null && Nights is { Suggestion: not NightSuggestion.None };

    /// <summary>The name of the app the nights come from, as the card says it under its title.</summary>
    public static string? Source(string provider) => WearableApp.Find(provider)?.Name;

    /// <summary>The adjustment the run follows (#909), from <c>?adjust=</c> and posted again with what was done; null for the plan as written.</summary>
    public NightSuggestion? Applied { get; private set; }

    /// <summary>What a lightening changed, each once: the parts show the old value struck and the new one.</summary>
    public IReadOnlyList<AdjustedValue> Changes { get; private set; } = [];

    /// <summary>The names of the parts an active recovery replaced, shown struck.</summary>
    public IReadOnlyList<string> Replaced { get; private set; } = [];

    /// <summary>The names of the movements of the plan, by id, for <see cref="Changes"/>.</summary>
    public IReadOnlyDictionary<Guid, string> MovementNames { get; private set; } = new Dictionary<Guid, string>();

    /// <summary>The adjustment of the address and of the form (#909): « lighten », « recover » or « wod ».</summary>
    public static string Code(NightSuggestion kind) => kind switch
    {
        NightSuggestion.Lighten => "lighten",
        NightSuggestion.Recover => "recover",
        NightSuggestion.LightenWod => "wod",
        _ => "",
    };

    private static NightSuggestion? Kind(string? adjust) => adjust switch
    {
        "lighten" => NightSuggestion.Lighten,
        "recover" => NightSuggestion.Recover,
        "wod" => NightSuggestion.LightenWod,
        _ => null,
    };

    /// <summary>
    /// « Ta séance », and the card « Avant ta séance » on a plan of today when the nights suggest an adjustment (#909).
    /// With <paramref name="adjust"/>, the plan as adjusted: nothing is saved before the run is validated.
    /// </summary>
    public async Task<IActionResult> OnGetAsync(Guid id, string? adjust = null)
    {
        if (await Find(id, tracked: false) is not { } session)
        {
            return NotFound();
        }

        if (!await Runnable(session))
        {
            return Redirect(IndexModel.PageUrl(session.Id));
        }

        if (Kind(adjust) is { } kind)
        {
            Adjust(session, kind);
        }

        if (session.PerformedOn == await clock.Today())
        {
            await ReadNights();
        }

        return await Render(session);
    }

    // The bands of the athlete's nights of the last weeks, or how many nights they still need.
    private async Task ReadNights()
    {
        var today = await clock.Today();
        var since = today.AddDays(-(NightBands.RecentNights + NightBands.BaselineNights));
        var nights = await db.Nights.AsNoTracking().Where(n => n.WakeDate > since && n.WakeDate <= today).ToListAsync();
        Nights = NightBands.Read(nights, today, await clock.Zone());
        Waiting = Nights is null ? NightBands.Wait(nights, today) : null;
    }

    /// <summary>
    /// Applies an adjustment to the plan in memory (#909): the run, and its validation, follow the plan so adjusted. The
    /// session's <see cref="Session.UpdatedAt"/> stays, which the validation is checked against.
    /// </summary>
    private void Adjust(Session session, NightSuggestion kind)
    {
        Applied = kind;
        MovementNames = session.Parts.SelectMany(p => p.Movements.Select(m => (m.MovementId, m.Movement?.Name))
                .Concat(p is StrengthPart force ? force.Sets.Select(s => (s.MovementId, s.Lift?.Name)) : []))
            .Where(m => m.Name is not null).DistinctBy(m => m.MovementId).ToDictionary(m => m.MovementId, m => m.Name!);
        if (kind == NightSuggestion.Recover)
        {
            var letter = 'A';
            Replaced = [.. SessionRun.Paced(session).Select(s => s.Part).Distinct()
                .Select(p => p.IsWarmup ? text["Run.Warmup"].Value : $"{partText.Type(p)} {letter++}")];
            SessionAdjustment.Recover(session, text["Prep.Recovery.Part", SessionAdjustment.RecoveryMinutes]);
            return;
        }

        Changes = SessionAdjustment.Lighten(session, kind == NightSuggestion.LightenWod, StandardOf);
    }

    // A dumbbell or a kettlebell takes its standard list; any other load is counted in plates.
    private StandardKind? StandardOf(PartMovement line) =>
        line.Movement is { IsSeeded: true } movement ? Standards.For(catalogue.Find(movement.NameKey)?.Implements, QuantityUnit.Kg) : null;

    /// <summary>
    /// Saves what was done (#266). A run finished without a network comes later from the outbox (#269, ADR 0025): a
    /// refusal is then answered with the page, never with a redirect, which would count as applied and drop it.
    /// </summary>
    public async Task<IActionResult> OnPostAsync(Guid id, long version, long? startedAt, long? endedAt, List<StepResult> results, int? rpe = null, Dictionary<int, ScoreInput>? scores = null, Guid? workout = null, int? durationMinutes = null, string? adjust = null)
    {
        if (await Find(id, tracked: true) is not { } session)
        {
            return NotFound();
        }

        if (!await Runnable(session))
        {
            return Request.Headers.ContainsKey(AppliedOnce.Header) ? await Render(session, "done") : Redirect(IndexModel.PageUrl(session.Id));
        }

        // The steps posted are those of the plan as it was when the run began.
        if (version != session.UpdatedAt.UtcTicks)
        {
            return await Render(session, "changed");
        }

        // #909: the run followed the plan as adjusted before it began, which is saved as if it had been written so.
        if (Kind(adjust) is { } kind)
        {
            Adjust(session, kind);
        }

        var variants = await Variants(results, SessionRun.Steps(session));
        RunResult Read(StepResult r) => new(
            int.TryParse(r.Reps, NumberStyles.None, CultureInfo.InvariantCulture, out var reps) ? reps : null,
            decimal.TryParse(r.Load, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var load) ? load : null,
            int.TryParse(r.Seconds, NumberStyles.None, CultureInfo.InvariantCulture, out var seconds) ? Math.Min(seconds, RenfoPlanner.MaxHoldSeconds) : null,
            r.Failed,
            int.TryParse(r.Reserve, NumberStyles.None, CultureInfo.InvariantCulture, out var reserve) && reserve <= FirstPrSearch.MaxReserve ? reserve : null,
            r.Extra ? null : variants.GetValueOrDefault(r.Step));
        var done = results.Where(r => !r.Extra).DistinctBy(r => r.Step).ToDictionary(r => r.Step, Read);
        var extras = results.Where(r => r.Extra).Select(r => new RunExtra(r.Step, Read(r))).ToList();
        // ADR 0049: each WOD done has its score, under the rules of the form.
        var (scored, refused) = Scores(session, done.Keys, scores ?? []);
        if (refused.Count > 0)
        {
            return await Render(session, "score", refused);
        }

        // Dated when the run started, in the athlete's zone, never in the future.
        var now = time.GetUtcNow();
        var started = startedAt is { } ms && ms > 0 && ms <= now.ToUnixTimeMilliseconds() ? DateTimeOffset.FromUnixTimeMilliseconds(ms) : now;
        if (!SessionRun.Finish(session, done, (await clock.ToLocal(started)).DateTime, now, extras, scored))
        {
            return await Render(session, "empty");
        }

        session.Rate(rpe, now);
        // ADR 0061: the end was taken on the phone, so that a run saved later from the outbox is not lengthened. A run
        // without a start or an end, or kept for more than a day, has no duration.
        if (startedAt is > 0 && endedAt is { } end)
        {
            var seconds = (Math.Min(end, now.ToUnixTimeMilliseconds()) - startedAt.Value) / 1000;
            if (seconds is > 0 and <= 86400)
            {
                session.TimeRun((int)seconds, now);
            }
        }

        // #906: a duration typed at the end of the run is the session's, and nothing overwrites it.
        if (durationMinutes is >= DurationModel.Least and <= DurationModel.Most)
        {
            session.TypeDuration(durationMinutes.Value * 60, now);
        }

        // The workout found at the end of the run, left ticked (#903): one of the athlete's, linked to no session yet.
        if (workout is { } chosen && await db.ConnectedWatch(athlete.Id!.Value) is not null
            && await db.Workouts.SingleOrDefaultAsync(w => w.Id == chosen) is { } found)
        {
            found.Link(session.Id);
        }

        var recorded = await PrRecorder.Apply(db, session, now);
        await db.SaveChangesAsync();
        PrRecorder.Tell(TempData, recorded, Request);
        PrRecorder.TellToTry(TempData, Request, session);
        var card = IndexModel.PageUrl(session.Id);
        // It waited on the phone, maybe for hours: the athlete is told it arrived.
        if (Request.Headers.ContainsKey(AppliedOnce.Queued))
        {
            await TellWhenSaved(card, recorded);
        }

        return Redirect(card);
    }

    /// <summary>
    /// « Chercher ma séance Polar » (#903, ADR 0061 section 4, view 3): checks Polar at once, then answers the « Montre »
    /// card of the summary, with the workout of the run ticked, or « Pas encore là ». The run is from
    /// <paramref name="startedAt"/> to <paramref name="endedAt"/>, taken on the phone; nothing is saved.
    /// </summary>
    public async Task<IActionResult> OnPostWatchAsync(Guid id, long? startedAt, long? endedAt)
    {
        if (await db.Sessions.AsNoTracking().SingleOrDefaultAsync(s => s.Id == id) is not { } session || !await Runnable(session)
            || await db.ConnectedWatch(athlete.Id!.Value) is not { } watch)
        {
            return NotFound();
        }

        await check.Ask(athlete.Id!.Value, HttpContext.RequestAborted);
        var now = time.GetUtcNow();
        var ended = endedAt is { } end && end > 0 && end <= now.ToUnixTimeMilliseconds() ? DateTimeOffset.FromUnixTimeMilliseconds(end) : now;
        var started = startedAt is { } start && start > 0 && start <= ended.ToUnixTimeMilliseconds() ? DateTimeOffset.FromUnixTimeMilliseconds(start) : ended;
        var zone = await clock.Zone();
        var found = await db.RunWorkout(session.Id, started, ended, zone);
        return Partial("_RunWatch", new RunWatch(watch, true, found is null ? null : WorkoutView.Of(found, zone, text)));
    }

    // The score of every WOD part done, or why one is refused, said with the part's name as the run calls it.
    private (Dictionary<int, SessionPart> Scored, List<string> Refused) Scores(Session session, IEnumerable<int> done, Dictionary<int, ScoreInput> posted)
    {
        var steps = SessionRun.Steps(session);
        var names = Lettered(session);
        var scored = new Dictionary<int, SessionPart>();
        var refused = new List<string>();
        foreach (var part in done.Where(i => i >= 0 && i < steps.Count && steps[i].Kind == RunStepKind.Wod).Select(i => steps[i].Part).Distinct())
        {
            var (score, errors) = SessionInput.Score(part, (posted.GetValueOrDefault(part.Position) ?? new ScoreInput()).Fields());
            if (score is not null)
            {
                scored[part.Position] = score;
                continue;
            }

            var tiles = TilesOf(part);
            refused.AddRange(errors.Select(e => $"{partText.Type(part)} {names[part]} : " + (e.Line is { } line && line < tiles.Count
                ? text["LastRound.Error", tiles[line].Name, CountOf(tiles[line])].Value
                : text["Error." + e.Code].Value)));
        }

        return (scored, refused);
    }

    /// <summary>"15", or "15 cal": what a tile counts in one round.</summary>
    public static string CountOf(Tile tile) => tile.Unit is { } unit ? $"{tile.Count} {Quantity.Code(unit)}" : tile.Count.ToString(CultureInfo.InvariantCulture);

    private static List<Tile> TilesOf(SessionPart part) => TilesOf(part, out _);

    /// <summary>The tiles of a part's last round, and the rounds its lines make from their sets (#684), null when they are typed.</summary>
    private static List<Tile> TilesOf(SessionPart part, out int? setRounds)
    {
        var lines = part.Lines();
        var fields = SessionInput.PlannedFields(part).Movements!;
        var (rounds, counts) = SessionInput.RoundCounts(fields);
        setRounds = rounds;
        return [.. fields.Select((line, i) => new Tile(lines[i][0].Movement?.Name ?? "", counts[i], SessionInput.LineUnit(line)))];
    }

    // The letter of each part but the warm-up, as the run names them.
    private static Dictionary<SessionPart, char?> Lettered(Session session)
    {
        var letter = 'A';
        return SessionRun.Paced(session).Select(s => s.Part).Distinct().ToDictionary(p => p, p => p.IsWarmup ? null : (char?)letter++);
    }

    // The variants the run says it used (#305): only a movement of the ladder of the planned one counts, on a set that can be scaled.
    private async Task<Dictionary<int, RunVariant>> Variants(List<StepResult> results, IReadOnlyList<RunStep> steps)
    {
        var asked = results.Where(r => !r.Extra && !string.IsNullOrWhiteSpace(r.Movement) && r.Step >= 0 && r.Step < steps.Count && SessionRun.CanScale(steps[r.Step]))
            .DistinctBy(r => r.Step)
            .Select(r => (r.Step, Seed: catalogue.LadderOf(Movement.KeyOf(steps[r.Step].Movement!))?.FirstOrDefault(m => Movement.KeyOf(m.Name) == Movement.KeyOf(r.Movement!)),
                Planned: Movement.KeyOf(steps[r.Step].Movement!)))
            .Where(a => a.Seed is not null && Movement.KeyOf(a.Seed.Name) != a.Planned)
            .ToList();
        if (asked.Count == 0)
        {
            return [];
        }

        var keys = asked.Select(a => Movement.KeyOf(a.Seed!.Name)).Distinct().ToList();
        var ids = await db.Movements.AsNoTracking().Where(m => keys.Contains(m.NameKey)).ToDictionaryAsync(m => m.NameKey, m => m.Id);
        var box = await db.Athletes.Where(a => a.Id == athlete.Id).Select(a => a.DefaultBoxCm).SingleAsync();
        return asked.Where(a => ids.ContainsKey(Movement.KeyOf(a.Seed!.Name)))
            .ToDictionary(a => a.Step, a => new RunVariant(ids[Movement.KeyOf(a.Seed!.Name)], a.Seed.Unit == QuantityUnit.Cm ? box : null));
    }

    /// <summary>The ladder of scaling of a set, easiest first, when it can be scaled (#305).</summary>
    public IReadOnlyList<SeedMovement>? Ladder(RunStep step) => SessionRun.CanScale(step) ? catalogue.LadderOf(Movement.KeyOf(step.Movement!)) : null;

    /// <summary>The athlete's default box height, which a box variant takes (#98, #305).</summary>
    public decimal BoxCm { get; private set; }

    // Once the answer says it is applied, and so committed: never for a change that was rolled back.
    private async Task TellWhenSaved(string url, IReadOnlyList<RepMaxRecord> recorded)
    {
        var devices = await db.PushSubscriptions.AsNoTracking().ToListAsync();
        var names = await db.Movements.AsNoTracking().Where(m => recorded.Select(r => r.MovementId).Contains(m.Id)).ToDictionaryAsync(m => m.Id, m => m.Name);
        var prs = string.Join(", ", recorded.Select(r => $"{names.GetValueOrDefault(r.MovementId)} {r.LoadKg.ToString("0.##", CultureInfo.CurrentCulture)} kg ({r.Reps}RM)"));
        var notification = new Notification(text["Run.Synced.Title"], recorded.Count > 0 ? text["Run.Synced.BodyPrs", prs] : text["Run.Synced.Body"], url);
        var response = Response;
        response.OnCompleted(async () =>
        {
            if (response.StatusCode == StatusCodes.Status204NoContent)
            {
                await Task.WhenAll(devices.Select(d => sender.Send(d, notification, CancellationToken.None)));
            }
        });
    }

    private async Task<IActionResult> Render(Session session, string? problem = null, IReadOnlyList<string>? scoreProblems = null)
    {
        Problem = problem;
        ScoreProblems = scoreProblems ?? [];
        BackUrl = IndexModel.PageUrl(session.Id);
        var settings = await db.Athletes.Where(a => a.Id == athlete.Id).Select(a => new { a.CountdownSeconds, a.PartRestSeconds, a.BarKg, a.DefaultBoxCm }).SingleAsync();
        (Countdown, BarKg, BoxCm) = (settings.CountdownSeconds, settings.BarKg, settings.DefaultBoxCm);
        Show(session, settings.PartRestSeconds);
        PlannedLifts = await db.PlannedLiftNames(session.PlannedLifts);
        Watch = await db.ConnectedWatch(athlete.Id!.Value);
        return Page();
    }

    /// <summary>A plan whose day has come, a WOD included (ADR 0049).</summary>
    private async Task<bool> Runnable(Session session) => session.IsPlanned && session.PerformedOn <= await clock.Today();

    private Task<Session?> Find(Guid id, bool tracked)
    {
        var sessions = db.Sessions
            .Include(s => s.Parts).ThenInclude(p => ((StrengthPart)p).Sets).ThenInclude(s => s.Lift)
            .Include(s => s.Parts).ThenInclude(p => p.Movements).ThenInclude(m => m.Movement)
            .Include(s => s.Parts).ThenInclude(p => p.Movements).ThenInclude(m => m.Quantities)
            .AsSplitQuery();
        return (tracked ? sessions : sessions.AsNoTracking()).SingleOrDefaultAsync(s => s.Id == id);
    }

    /// <summary>The rests between the sets of Force parts, which the kept progress of a run counts as steps (#711).</summary>
    public int SetRests => Blocks.Sum(b => b.Steps.Count(s => s.BetweenSets));

    private IReadOnlyList<int>? Rests(Session session, StrengthPart part) =>
        part.Sets.FirstOrDefault()?.Lift is { } lift && catalogue.Find(lift.NameKey) is { } seed
            ? ForceRests.Of(part, seed, session.PlannedLifts.Contains(lift.Id))
            : null;

    private void Show(Session session, int restSeconds)
    {
        Session = session;
        Equipment = SessionEquipment.For(session, catalogue);
        Skillsets = RenfoPlanner.Skillsets(session.PlannedSkills, skills, catalogue);
        var letter = 'A';
        Blocks = [.. SessionRun.Paced(session, restSeconds, part => Rests(session, part)).GroupBy(s => s.Part)
            .Select(g => new Block(g.Key, g.Key.IsWarmup ? null : letter++, [.. g], SessionEquipment.Of(g.Key, catalogue)))];
        Wods = [.. Blocks.Select((block, i) => (block, i)).Where(b => SessionRun.IsWod(b.block.Part))
            .Select(b => (b.block, b.i, Tiles: TilesOf(b.block.Part, out var setRounds), SetRounds: setRounds))
            .Select(b => new Wod(b.block, b.i, b.Tiles, b.block.Part.BenchmarkKey is null ? SessionInput.SumOfSets(SessionInput.PlannedFields(b.block.Part)) : 0, b.SetRounds))];
        var loads = BarbellLoads(Blocks.SelectMany(b => b.Steps)).ToList();
        Plates = Bars.ToDictionary(bar => bar, bar => BarbellPlates.Fewest(loads, bar));
    }
}
