using System.Globalization;
using Chalker.Domain;
using Chalker.Web.BodyMap;
using Chalker.Web.Data;
using Chalker.Web.Operations;
using Chalker.Web.Pages.Prs;
using Chalker.Web.Security;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;

namespace Chalker.Web.Pages.Sessions;

/// <summary>
/// The proposed Renfo for chosen skills (#204, ADR 0029), or for one or two lifts whose PR the athlete wants to raise
/// (#530, ADR 0046): the summary of the steps (#822, ADR 0056), or the long form without script and at <c>form=full</c>,
/// filled with the proposal of <see cref="RenfoPlanner"/>, the warm-up (#220) first,
/// then for lifts the Force part of each. The athlete changes what they like, then saves it as a plan. Nothing is
/// saved before. A choice that breaks a rule leads back to the choices; an address with both skills and lifts too.
/// </summary>
[Changes]
internal sealed class PlanModel(
    ChalkerDbContext db, Clock clock, MovementCatalogue catalogue, TimeProvider time, DataRequests dataRequests, SkillCatalogue skills,
    ChalkerSettings settings, IStringLocalizer<Resources.Sessions> text, PlaceCatalogue places,
    CurrentAthlete athlete, IStringLocalizer<Resources.Prs> prs, MovementAliases aliases, PartText parts) : FilledFormModel(db, clock, catalogue, time, dataRequests, aliases, parts)
{
    private const int WarmupGeneralMinutes = 4;

    private const int WarmupReps = 10;

    /// <summary>How far back the loads lifted are looked for.</summary>
    private const int HistorySessions = 30;

    private const string ChoicesUrl = "/skills/renfo";

    private const string LiftChoicesUrl = "/prs/renfo";

    public sealed record Summary(int Minutes, int WarmupMinutes, int Movements);

    public IReadOnlyList<Skill> Skills { get; private set; } = [];

    /// <summary>
    /// A chosen lift of a Renfo for its PR (ADR 0046): the 1RM it starts from, which is its own record, an estimate or a
    /// starting base (#681), and its Force part, drawn as the PR session draws a lift (<see cref="Attempt"/>).
    /// </summary>
    public sealed record LiftPick(Movement Lift, SeedMovement Seed, LiftStartMax Max, LiftPart Part, PrAttempt Attempt, string? Slug);

    /// <summary>What the card of a lift shows: its place in the long form, where the first has its sets open, or null on the summary; and whether the athlete changed its working sets, whose dose is then no longer the one proposed.</summary>
    public sealed record LiftCard(PlanModel Page, LiftPick Pick, int? Index, bool Changed = false);

    /// <summary>The chosen lifts, in the order of the address; empty for a Renfo for skills.</summary>
    public IReadOnlyList<LiftPick> Lifts { get; private set; } = [];

    /// <summary>The second chosen lift interferes with the first (<see cref="LiftInterference"/>): the page warns, nothing is refused.</summary>
    public Interference? Interference { get; private set; }

    public bool ForLifts => Lifts.Count > 0;

    /// <summary>The picker, with the same lifts ticked.</summary>
    public string LiftsBackUrl => LiftChoicesUrl + "?" + string.Join('&', Lifts.Select(l => $"lift={l.Lift.Id}"));

    /// <summary>The proposal again, with the first lift only.</summary>
    public string FirstLiftUrl => $"/sessions/plan?lift={Lifts[0].Lift.Id}";

    /// <summary>"Renfo Back squat, Deadlift".</summary>
    public string LiftsName => text["Name.Renfo", string.Join(", ", Lifts.Select(l => l.Lift.Name))].Value;

    /// <summary>
    /// The type of each chosen skill, by skill key (ADR 0035): the one the address asks for with
    /// <c>type[&lt;skill&gt;]</c>, else the proposed one. Never stored: every request works it out again.
    /// </summary>
    public IReadOnlyDictionary<string, RenfoType> Types { get; private set; } = new Dictionary<string, RenfoType>();

    /// <summary>The type Chalker proposes for each chosen skill, whatever the address asks for.</summary>
    public IReadOnlyDictionary<string, RenfoType> ProposedTypes { get; private set; } = new Dictionary<string, RenfoType>();

    /// <summary>The page that changes the types, with the skills and the types of this address.</summary>
    public string TypesUrl => "/sessions/plan/types" + Request.QueryString;

    private Dictionary<string, string> _asked = [];

    /// <summary>The area the Renfo is proposed for (#313, ADR 0034); none for an address without one, which filters nothing.</summary>
    public TrainingArea? Area { get; private set; }

    /// <summary>The place of <see cref="Area"/>, which names it with the area when it has several.</summary>
    public TrainingPlace? Place { get; private set; }

    /// <summary>Nothing of what the chosen skills need can be done in <see cref="Area"/>: there is no proposal.</summary>
    public bool NothingHere { get; private set; }

    /// <summary>The movements, the records and the sessions done from a plan, read once for the loads that the area may cap.</summary>
    private List<Movement> _movements = [];

    private List<RepMaxRecord> _records = [];

    private List<Session> _history = [];

    /// <summary>What the athlete has done of each skill: a skill in transfer practises the skill once a rep is done (#361).</summary>
    private SkillProgress _progress = null!;

    /// <summary>The athlete's 1RM in kg, recorded or estimated, by name key of the lift: what a movement needs to take strength.</summary>
    private Dictionary<string, decimal> _maxes = [];

    /// <summary>The estimate of the proposal as made, not of what the athlete changed since.</summary>
    public Summary? Estimate { get; private set; }

    public override (string Heading, string Submit) Texts => ("Plan.Form.Title", "Plan.Submit");

    public override bool Planning => true;

    public override string? CancelUrl => ForLifts ? "/prs" : "/skills";

    public override bool Proposing => true;

    public override string FormBackUrl => ForLifts ? LiftsBackUrl : ChoicesUrl;

    /// <summary>The long form is shown, not the steps.</summary>
    public bool Full { get; private set; }

    public override string FullUrl => $"{Request.Path}{Request.QueryString.Add("form", "full")}";

    public override string? Basis => "_PlanBasis";

    public override string? Rows => ForLifts ? null : "_PlanRows";

    public async Task<IActionResult> OnGetAsync(
        [FromQuery(Name = "skill")] List<string> skill, [FromQuery(Name = "type")] Dictionary<string, string>? type, string? area, [FromQuery(Name = "lift")] List<string> lift, string? form = null)
    {
        if (await Open(skill, type, area, lift) is { } back)
        {
            return Redirect(back);
        }

        Date = LocalNow;
        await Propose();
        Full = form == "full";
        if (!Full && !NothingHere)
        {
            await ShowSteps();
        }

        return Page();
    }

    public async Task<IActionResult> OnPostAsync(
        [FromQuery(Name = "skill")] List<string> skill, [FromQuery(Name = "type")] Dictionary<string, string>? type, [FromQuery] string? area, [FromQuery(Name = "lift")] List<string> lift)
    {
        if (await Open(skill, type, area, lift) is { } back)
        {
            return GoTo(back);
        }

        if (await Submit() is not { } input)
        {
            // The answer to a refused post is the form it came from.
            Full = Steps is null;
            if (!Full)
            {
                var posted = Parts;
                await Propose();
                await ShowSteps();
                Parts = posted;
            }

            return Page();
        }

        var session = Session.Create(input, Now);
        if (ForLifts)
        {
            session.PlanForLifts(Lifts.Select(l => l.Lift.Id), Area?.Key);
        }
        else
        {
            session.PlanFor(Skills, Area?.Key);
        }

        Db.Sessions.Add(session);
        await Db.SaveChangesAsync();
        return ShowSession(session);
    }

    /// <summary>The proposal as the steps open on it; the long form is shown when they cannot.</summary>
    private async Task ShowSteps()
    {
        await LoadMaxes(Today);
        Title = text[ForLifts ? "Filled.Lifts" : "Filled.Skills"];
        SessionJson = JsonOf(Parts, null, "edit", text[ForLifts ? "Filled.Lifts.Eyebrow" : "Filled.Skills.Eyebrow"]);
        Full = SessionJson is null;
    }

    /// <summary>The card of a lift whose sets the athlete changed (ADR 0056): the part as the script holds it, alone. Nothing is saved.</summary>
    public async Task<IActionResult> OnPostLiftAsync(
        [FromQuery(Name = "skill")] List<string> skill, [FromQuery(Name = "type")] Dictionary<string, string>? type, [FromQuery] string? area, [FromQuery(Name = "lift")] List<string> lift)
    {
        if (await Open(skill, type, area, lift) is not null || PlanOf(Parts)?.Parts is not [StrengthPart force] || force.LiftIds() is not [var id] || Lifts.FirstOrDefault(l => l.Lift.Id == id) is not { } pick)
        {
            return BadRequest();
        }

        // With the warm-up feature off no set is flagged: those lighter than the working sets proposed are the warm-up.
        var lightest = pick.Part.Sets.Where(s => !s.IsWarmup).Min(s => s.LoadKg);
        var part = pick.Part with { Sets = [.. force.Sets.OrderBy(s => s.Position).Select(s => new LiftSet(s.Reps, s.LoadKg, settings.WarmupEnabled ? s.IsWarmup : s.LoadKg < lightest))] };
        var changed = !part.Sets.Where(s => !s.IsWarmup).SequenceEqual(pick.Part.Sets.Where(s => !s.IsWarmup));
        return Partial("_PlanLiftCard", new LiftCard(this, pick with { Part = part, Attempt = Attempt(part, pick.Max) }, null, changed));
    }

    /// <summary>
    /// Another movement on a line of a proposed Renfo part (ADR 0056), drawn at random or, with <paramref name="movement"/>,
    /// chosen: the rules are those of the long form. The whole session is sent, since a draw offers nothing that is already in
    /// it. Answers the part as the steps hold it, or no part when there is nothing else to draw. The plan is not saved.
    /// </summary>
    public async Task<IActionResult> OnPostMoveAsync(
        [FromQuery(Name = "skill")] List<string> skill, [FromQuery(Name = "type")] Dictionary<string, string>? type, [FromQuery] string? area, [FromQuery(Name = "lift")] List<string> lift,
        [FromQuery] int part, [FromQuery] int line, [FromQuery] string? movement)
    {
        if (await Open(skill, type, area, lift) is not null || part < 0 || part >= Parts.Count)
        {
            return BadRequest();
        }

        // A movement the athlete just named is added first, as the picker of the long form does.
        await ResolveNewMovements();
        if (PlanOf([Parts[part]])?.Parts is not [AccessoryPart { IsWarmup: false } alone])
        {
            return BadRequest();
        }

        // The steps count a Renfo in rounds, the proposal in times: as saved, they are one.
        var form = PartForm.From(alone);
        form.Drawn = Parts[part].Drawn;
        Parts[part] = form;
        if (line < 0 || line >= form.Movements.Count || Choices.Find(form.Movements[line]) is not { IsRest: false } old)
        {
            return BadRequest();
        }

        if (movement is null)
        {
            if (!CanDraw(form, line))
            {
                return Answer(null);
            }

            await Draw(form, line);
        }
        else
        {
            if (await ChoiceOf(movement) is not { IsRest: false } choice)
            {
                return BadRequest();
            }

            form.Replacing = line;
            form.Replace(choice, Choices, PartView(part).DefaultFor);
            await Replaced(form, line, old);
        }

        FillLines();
        return PlanOf([form]) is { } changed && StepsOf(changed) is [var answer] ? Answer(answer) : BadRequest();

        ContentResult Answer(SessionSteps.Part? given) =>
            Content(System.Text.Json.JsonSerializer.Serialize(new { part = given, drawn = form.Drawn }, System.Text.Json.JsonSerializerOptions.Web), "application/json");
    }

    /// <summary>
    /// Reads the choice of the address, skills or lifts (ADR 0046), and what the proposal needs. Returns the page of the
    /// choices to go back to when the address is not a choice; an address with both skills and lifts is not.
    /// </summary>
    private async Task<string?> Open(List<string> skill, Dictionary<string, string>? type, string? area, List<string> lift)
    {
        _asked = type ?? [];
        ChooseArea(area);
        if (lift.Count > 0)
        {
            await Prepare();
            if (skill.Count > 0 || !await ChooseLifts(lift))
            {
                return LiftChoicesUrl;
            }
        }
        else
        {
            if (!await Choose(skill))
            {
                return ChoicesUrl;
            }

            await Prepare();
        }

        await ChooseTypes();
        return null;
    }

    /// <summary>The area of this key; an unknown one counts as none (ADR 0034).</summary>
    private void ChooseArea(string? key)
    {
        Area = places.FindArea(key);
        Place = places.All.FirstOrDefault(p => p.Areas.Contains(Area));
    }

    private async Task<bool> Choose(IReadOnlyList<string> keys)
    {
        Skills = RenfoPlanner.Choose(keys, skills, await Db.SkillProgress(skills)) ?? [];
        return Skills.Count > 0;
    }

    /// <summary>
    /// The lifts of the address, by movement id (ADR 0046): one or two different seeded lifts offered for a Renfo, that
    /// the area, when there is one, can hold. False for anything else, which leads back to the picker.
    /// </summary>
    private async Task<bool> ChooseLifts(IReadOnlyList<string> asked)
    {
        var lifts = await Db.Movements.AsNoTracking().Where(m => m.IsLift).ToListAsync();
        var chosen = asked.Select(a => Guid.TryParse(a, out var id) ? lifts.FirstOrDefault(m => m.Id == id && m.IsSeeded) : null).ToList();
        if (chosen.Any(m => m is null) || RenfoPlanner.ChooseLifts([.. chosen.Select(m => m!.Name)], Catalogue) is not { } seeds
            || Area is { } area && seeds.Any(s => !area.Allows(s)))
        {
            return false;
        }

        var records = await Db.RepMaxRecords.AsNoTracking().ToListAsync();
        Lifts = [.. chosen.Zip(seeds, (lift, seed) =>
        {
            var max = LiftStart.Of(lift!, lifts, records, Catalogue, Today, Athlete?.Sex)!;
            var part = RenfoPlanner.LiftPartOf(seed, max.LoadKg, Bar);
            return new LiftPick(lift!, seed, max, part, Attempt(part, max), BodyMapMarkup.Slug(seed.Name));
        })];
        Interference = Lifts.Count == 2 ? LiftInterference.Between(Lifts[0].Seed, Lifts[1].Seed) : null;
        return true;
    }

    /// <summary>The athlete's bar: no load of a lift is under it.</summary>
    private decimal Bar => Athlete?.BarKg ?? Chalker.Domain.Athlete.Bars[0];

    /// <summary>
    /// The Force part of a lift as the chart and the tiles of the PR session read it (ADR 0045): the warm-up sets, then
    /// the working sets, each followed by its rest, and the 1RM as the line. No target: a Renfo does not attempt the PR.
    /// </summary>
    private static PrAttempt Attempt(LiftPart part, LiftStartMax max)
    {
        var sets = part.Sets.Select((set, i) => new PrSet(set.Reps, set.LoadKg, set.IsWarmup ? PrSetKind.Warmup : PrSetKind.Attempt,
            i == part.Sets.Count - 1 ? 0 : set.IsWarmup ? RenfoPlanner.LiftWarmupRestSeconds : part.Prescription.RestSeconds)).ToList();
        var basis = max.Kind == LiftStartKind.Base ? PrBasis.Start : max.IsRecord ? PrBasis.Record : PrBasis.Estimate;
        return new PrAttempt(basis, part.Prescription.Reps, part.Prescription == Prescription.DropLift, sets, max.LoadKg, null, null, null, null);
    }

    /// <summary>The rest after the working sets of a lift, as the page says it: « 3 min ».</summary>
    public string Rest(LiftPick pick) => prs["Plan.Rest.Min", pick.Part.Prescription.RestSeconds / 60].Value;

    /// <summary>The sets of a lift as tiles, the rests between them as tiles too, with the share of the 1RM of each.</summary>
    public IReadOnlyList<PrPlanModel.SetTile> Tiles(LiftPick pick) => PrPlanModel.Tiles(pick.Attempt, pick.Lift.Name, pick.Max.LoadKg, pick.Max.Kind == LiftStartKind.Base ? EffortOf.Start : pick.Max.IsRecord ? EffortOf.Max : EffortOf.Estimate, prs);

    public string Chart(LiftPick pick) => PrChart.Render(pick.Attempt, pick.Lift.Name, prs).ToString()!;

    public string Legend(LiftPick pick) => PrChart.Legend(pick.Attempt, prs).ToString()!;

    /// <summary>Works out the athlete's 1RM of today and, from them and the progress, the type of each chosen skill.</summary>
    private async Task ChooseTypes()
    {
        _maxes = await Maxes(Db, Catalogue, Today);
        _progress = await Db.SkillProgress(skills);
        _movements = await Db.Movements.AsNoTracking().ToListAsync();
        _records = await Db.RepMaxRecords.AsNoTracking().ToListAsync();
        _history = await History();
        ProposedTypes = RenfoPlanner.Types(Skills, _progress, Catalogue, _maxes);
        Types = RenfoPlanner.Types(Skills, _progress, Catalogue, _maxes, _asked);
    }

    /// <summary>The athlete's 1RM in kg of this day, recorded or estimated, by name key of the lift.</summary>
    internal static async Task<Dictionary<string, decimal>> Maxes(ChalkerDbContext db, MovementCatalogue catalogue, DateOnly today)
    {
        var lifts = await db.Movements.AsNoTracking().Where(m => m.IsLift).ToListAsync();
        var records = await db.RepMaxRecords.AsNoTracking().ToListAsync();
        return lifts.Select(lift => (lift.NameKey, Max: OneRepMaxes.Of(lift.Id, records, catalogue.RatiosFor(lift, lifts), today)))
            .Where(lift => lift.Max is not null)
            .ToDictionary(lift => lift.NameKey, lift => lift.Max!.LoadKg);
    }

    private async Task Propose()
    {
        // With the warm-up feature off (ADR 0022) a flag counts for nothing, so no warm-up is proposed.
        var warmupSeconds = settings.WarmupEnabled ? RenfoPlanner.WarmupSeconds : 0;
        var partRest = await Db.Athletes.Where(a => a.Id == athlete.Id).Select(a => a.PartRestSeconds).SingleAsync();
        var proposal = ForLifts
            ? RenfoPlanner.ForLifts([.. Lifts.Select(l => l.Seed)], Catalogue, _maxes, Lifts.ToDictionary(l => l.Lift.NameKey, l => l.Max.LoadKg), Bar, warmupSeconds, partRest, At)
            : RenfoPlanner.For(Skills, Catalogue, warmupSeconds, partRest, Types, _maxes, _progress, At);
        var (movements, records, history) = (_movements, _records, _history);

        Parts = [];
        NothingHere = !ForLifts && Area is not null && proposal.Blocks.Count == 0;
        if (NothingHere)
        {
            return;
        }

        if (settings.WarmupEnabled)
        {
            Parts.Add(Warmup(proposal));
        }

        // ADR 0046: the Force part of each lift, before its supports; its warm-up sets flagged when the feature is on.
        foreach (var lift in proposal.Lifts)
        {
            var pick = Lifts.Single(l => l.Seed.Name == lift.Lift);
            Parts.Add(new PartForm
            {
                Type = "strength",
                Lifts = [pick.Lift.Id.ToString()],
                ForceCapMin = Number(RenfoPlanner.LiftCapMinutes),
                Sets = [.. lift.Sets.Select(set => new SetForm
                {
                    Lift = 0,
                    Reps = Number(set.Reps),
                    Load = PartForm.Number(set.LoadKg),
                    Warmup = settings.WarmupEnabled && set.IsWarmup,
                })],
            });
        }

        var supersets = 0;
        foreach (var block in proposal.Blocks)
        {
            var prescription = block.Prescription;
            var part = new PartForm { Type = "accessory", Times = Number(prescription.Sets) };
            if (block.Practice is { } practice)
            {
                Parts.Add(PracticePart(part, block.Movements[0], practice, prescription, movements));
                continue;
            }

            var target = Target([.. block.Movements.Select(name => (name, prescription))]);
            part.Description = block.Movements.Count > 1 ? text["Plan.Part.Superset", (char)('A' + supersets++), target].Value : target;
            foreach (var name in block.Movements)
            {
                var movement = movements.Single(m => m.NameKey == Movement.KeyOf(name));
                var line = part.Movements.Count;
                part.Movements.Add(movement.Id.ToString());
                var held = RenfoPlanner.IsHeld(Seed(name));
                part.Reps.Add(held ? null : Number(prescription.Reps));
                // #714: a hold whose load is to be chosen is shown unfolded, with its empty field.
                part.Open.Add(held && Hold(movement, movements, records, history) is { Value: "" });
                if ((held ? Hold(movement, movements, records, history) : Load(movement, movements, records, history, prescription)) is var (unit, value, pair))
                {
                    part.Qty.Add(new QuantityForm { Line = line, Unit = unit, Value = value, Pair = pair });
                }
            }

            var rest = Choices.All.First(m => m.IsRest);
            part.Movements.Add(rest.Id.ToString());
            part.Reps.Add(PartText.Duration(prescription.RestSeconds));
            part.Open.Add(false);
            Parts.Add(part);
        }

        FillLines();
        var minutes = (int)Math.Ceiling((proposal.Seconds + warmupSeconds) / 60m);
        Estimate = new Summary(minutes, warmupSeconds / 60, proposal.Movements.Count());
    }

    /// <summary>What the area allows, with the barbell loads the proposal would give; null without an area.</summary>
    private AreaFilter? At => Area is null ? null : new AreaFilter(Area, BarbellKg);

    /// <summary>
    /// The barbell load a movement would be proposed with, for the area to cap (ADR 0034); null for a movement that
    /// does not use the barbell, or that has no load.
    /// </summary>
    private decimal? BarbellKg(SeedMovement seed, Prescription prescription)
    {
        if (!seed.IsLift && seed.Implements?.Contains("barbell") != true)
        {
            return null;
        }

        var movement = _movements.SingleOrDefault(m => m.NameKey == Movement.KeyOf(seed.Name));
        var proposed = movement is null ? null
            : RenfoPlanner.IsHeld(seed) ? Hold(movement, _movements, _records, _history)
            : Load(movement, _movements, _records, _history, prescription);
        return proposed is { Unit: var unit, Value: var value } && unit == Quantity.Code(QuantityUnit.Kg)
            && decimal.TryParse(value, NumberStyles.Number, CultureInfo.InvariantCulture, out var kg) ? kg : null;
    }

    /// <summary>
    /// The part of a practice (#361): the skill or its regression alone, its sets and rest, no load, and the target of
    /// its kind with the instruction of the regression in the note of the part.
    /// </summary>
    private PartForm PracticePart(PartForm part, string name, Practice practice, Prescription prescription, List<Movement> movements)
    {
        var movement = movements.Single(m => m.NameKey == Movement.KeyOf(name));
        part.Description = PracticeText(practice, prescription);
        part.Movements.Add(movement.Id.ToString());
        if (RenfoPlanner.IsHeld(Seed(name)))
        {
            part.Reps.Add(null);
            part.Qty.Add(new QuantityForm { Line = 0, Unit = Quantity.Code(QuantityUnit.Second), Value = Number(prescription.Reps) });
        }
        else
        {
            part.Reps.Add(Number(prescription.Reps));
        }

        part.Movements.Add(Choices.All.First(m => m.IsRest).Id.ToString());
        part.Reps.Add(PartText.Duration(prescription.RestSeconds));
        return part;
    }

    /// <summary>What a practice says: the type, the amount to aim for, and the instruction of its regression.</summary>
    private string PracticeText(Practice practice, Prescription prescription)
    {
        var target = practice.Kind switch
        {
            PracticeKind.Skill or PracticeKind.Rope => text["Plan.Part.Practice.Half", prescription.Reps].Value,
            PracticeKind.Hold => text["Plan.Part.Practice.HalfSeconds", prescription.Reps].Value,
            PracticeKind.Negative => text["Plan.Part.Practice.Negative", prescription.MinReps, prescription.MaxReps].Value,
            PracticeKind.ShortHold => text["Plan.Part.Practice.ShortHold", prescription.MinReps, prescription.MaxReps].Value,
            PracticeKind.Drill => text["Plan.Part.Practice.Reps", prescription.MinReps, prescription.MaxReps].Value,
            _ => text["Plan.Part.Practice.Easier", prescription.MinReps, prescription.MaxReps].Value,
        };
        if (practice.Instruction is { } instruction)
        {
            target += " " + text["Plan.Part.Practice.Instruction", text[$"Plan.Regression.{instruction}"].Value].Value;
        }

        return text["Plan.Part.Target", text["Plan.Part.Type.Transfer"].Value, target].Value;
    }

    /// <summary>The last done sessions that were plans, the most recent first: what the athlete really lifted (#323).</summary>
    private Task<List<Session>> History() => Db.Sessions.AsNoTracking()
        .Where(s => !s.IsPlanned && s.PlannedSets.Any())
        .OrderByDescending(s => s.PerformedOn).ThenByDescending(s => s.PerformedAt).ThenByDescending(s => s.CreatedAt)
        .Take(HistorySessions)
        .Include(s => s.PlannedSets)
        .Include(s => s.Parts).ThenInclude(p => p.Movements).ThenInclude(m => m.Movement)
        .Include(s => s.Parts).ThenInclude(p => p.Movements).ThenInclude(m => m.Quantities)
        .AsSplitQuery()
        .ToListAsync();

    /// <summary>
    /// The quantity of a held movement, one per line: the load of one that has a load, empty when there is nothing to
    /// work it out from (#714), its time then being told beside it; else the time.
    /// </summary>
    private (string Unit, string Value, bool Pair)? Hold(Movement movement, List<Movement> movements, List<RepMaxRecord> records, List<Session> history) =>
        Load(movement, movements, records, history, Prescription.Base)
        ?? (RenfoPlanner.IsLoadedHold(movement.Name)
            ? (Quantity.Code(QuantityUnit.Kg), "", RenfoPlanner.IsHeldInEachHand(movement.Name))
            : (Quantity.Code(QuantityUnit.Second), Number(RenfoPlanner.HoldSeconds), false));

    /// <summary>The load proposed for the loaded hold of a line, with where it comes from (#714).</summary>
    protected override HoldLoad? HoldOf(PartForm part, int line)
    {
        if (_movements.SingleOrDefault(m => m.Id.ToString() == part.Movements[line]) is not { } movement || !RenfoPlanner.IsLoadedHold(movement.Name))
        {
            return null;
        }

        if (Lifted(movement, _history, Prescription.Base) is { } lifted)
        {
            return new HoldLoad(lifted.Value, false, text["Plan.Hold.Lifted"]);
        }

        var eachHand = RenfoPlanner.IsHeldInEachHand(movement.Name);
        if (FromMax(movement, _movements, _records, Prescription.Base) is not { } load)
        {
            return new HoldLoad("", false, eachHand
                ? text["Plan.Hold.None", RenfoPlanner.HoldSeconds]
                : text["Plan.Hold.None.Bar", RenfoPlanner.HoldSeconds, PartForm.Number(Bar)]);
        }

        var reference = eachHand ? RenfoPlanner.BellReferences[movement.Name].Lift : RenfoPlanner.BarbellReferences[movement.Name].Lift;
        if (MaxOf(reference, _movements, _records) is not { } max)
        {
            var (from, _) = RenfoPlanner.HoldEstimates[movement.Name];
            return new HoldLoad(load.Value, true, text["Plan.Hold.Estimated", from, Half(MaxOf(from, _movements, _records)!.LoadKg), reference]);
        }

        var kind = text[max.Source == OneRepMaxSource.Recorded && !max.Converted ? "Plan.Hold.Max" : "Plan.Hold.Max.Estimated"].Value;
        return new HoldLoad(load.Value, false, eachHand ? text["Plan.Hold.EachHand", kind, reference, Half(max.LoadKg)]
            : text["Plan.Hold.Share", Number((int)(100 * Prescription.Base.LoadShare)), kind, reference, Half(max.LoadKg)]);
    }

    /// <summary>A 1RM as the pages say it, to 0.5 kg.</summary>
    private static string Half(decimal kg) => PartForm.Number(Math.Round(kg * 2, MidpointRounding.AwayFromZero) / 2);

    /// <summary>
    /// The load a movement is proposed with for its prescription. One done from a plan before with the same
    /// prescription follows what was lifted (#323, #357); one planned with another starts again from the 1RM. A power
    /// movement is always at its share of the 1RM, and at what was lifted last only without one. From the 1RM, a lift
    /// starts at the share of the prescription, another barbell, dumbbell or kettlebell movement at a share of its
    /// reference lift's; else null, and the athlete chooses it.
    /// </summary>
    private (string Unit, string Value, bool Pair)? Load(Movement movement, List<Movement> movements, List<RepMaxRecord> records, List<Session> history, Prescription prescription)
    {
        var lifted = Lifted(movement, history, prescription);
        return prescription == Prescription.Power
            ? FromMax(movement, movements, records, prescription) ?? lifted
            : lifted ?? FromMax(movement, movements, records, prescription);
    }

    /// <summary>The load that follows what was lifted from a plan before; null without one.</summary>
    private (string Unit, string Value, bool Pair)? Lifted(Movement movement, List<Session> history, Prescription prescription)
    {
        var implements = Catalogue.Find(movement.NameKey)?.Implements;
        var barbellMovement = movement.IsLift || implements?.Contains("barbell") == true;
        return LoadProgression.Next(history, movement.Id, Standards.For(implements, QuantityUnit.Kg), barbellMovement, prescription) is var (load, pair)
            ? (Quantity.Code(QuantityUnit.Kg), PartForm.Number(load), pair)
            : null;
    }

    /// <summary>The athlete's 1RM of a seeded lift, recorded or estimated as everywhere (ADR 0020); null without one.</summary>
    private OneRepMax? MaxOf(string lift, List<Movement> movements, List<RepMaxRecord> records)
    {
        var lifts = movements.Where(m => m.IsLift).ToList();
        var asked = lifts.Single(m => m.NameKey == Movement.KeyOf(lift));
        return OneRepMaxes.Of(asked.Id, records, Catalogue.RatiosFor(asked, lifts), Today);
    }

    /// <summary>The load of a movement from a 1RM, its own or that of its reference lift; null without one.</summary>
    private (string Unit, string Value, bool Pair)? FromMax(Movement movement, List<Movement> movements, List<RepMaxRecord> records, Prescription prescription)
    {
        var lifts = movements.Where(m => m.IsLift).ToList();
        OneRepMax? Max(Movement lift) => OneRepMaxes.Of(lift.Id, records, Catalogue.RatiosFor(lift, lifts), Today);
        var kg = Quantity.Code(QuantityUnit.Kg);
        if (movement.IsLift && Max(movement) is { } max)
        {
            return (kg, PartForm.Number(RenfoPlanner.Load(max.LoadKg, prescription)), false);
        }

        if (RenfoPlanner.BarbellReferences.TryGetValue(movement.Name, out var barbell)
            && Max(lifts.Single(m => m.NameKey == Movement.KeyOf(barbell.Lift))) is { } referenceMax)
        {
            return (kg, PartForm.Number(RenfoPlanner.BarbellLoad(referenceMax.LoadKg, barbell.Share, prescription)), false);
        }

        // #714: without one, a hold may estimate the 1RM of its reference lift from another lift.
        if (RenfoPlanner.HoldEstimates.TryGetValue(movement.Name, out var estimate) && MaxOf(estimate.From, movements, records) is { } from)
        {
            return (kg, PartForm.Number(RenfoPlanner.BarbellLoad(from.LoadKg * estimate.Ratio, barbell.Share, prescription)), false);
        }

        return RenfoPlanner.BellReferences.TryGetValue(movement.Name, out var reference)
            && Max(lifts.Single(m => m.NameKey == Movement.KeyOf(reference.Lift))) is { } liftMax
            && Standards.For(Seed(movement.Name).Implements, QuantityUnit.Kg) is { } bell
            && RenfoPlanner.BellLoad(liftMax.LoadKg, reference, bell, prescription) is { } load
                ? (kg, PartForm.Number(load), reference.Pair)
                : null;
    }

    protected override async Task Draw(PartForm part, int line)
    {
        if (part.Warmup || Choices.Find(part.Movements[line]) is not { IsRest: false } current)
        {
            return;
        }

        var (names, restarted) = Alternatives(part, current.Name);
        if (names.Count == 0)
        {
            return;
        }

        if (restarted)
        {
            part.Drawn.Clear();
        }

        part.Drawn.Add(current.Name);
        var key = Movement.KeyOf(names[Random.Shared.Next(names.Count)]);
        var next = Choices.All.First(m => Movement.KeyOf(m.Name) == key);
        part.Replacing = null;
        await Propose(part, line, next, current);
        part.Rolled = line;
    }

    protected override bool CanDraw(PartForm part, int line) =>
        Choices.Find(part.Movements[line]) is { IsRest: false } current && Alternatives(part, current.Name).Names.Count > 0;

    private (IReadOnlyList<string> Names, bool Restarted) Alternatives(PartForm part, string current)
    {
        var inSession = Parts.SelectMany(p => p.Movements).Select(id => Choices.Find(id)?.Name).OfType<string>();
        if (ForLifts)
        {
            return RenfoPlanner.AlternativesForLifts(current, [.. Lifts.Select(l => l.Seed)], Catalogue, inSession, part.Drawn, _maxes, superset: Names(part).Count > 1, At);
        }

        return RenfoPlanner.Alternatives(current, Skills, skills, Catalogue, inSession, part.Drawn, superset: Names(part).Count > 1, Types, _maxes, _progress, At);
    }

    protected override async Task Replaced(PartForm part, int? line, MovementChoice? old)
    {
        if (line is { } l && !part.Warmup && Choices.Find(part.Movements[l]) is { IsRest: false } movement)
        {
            await Propose(part, l, movement, old);
        }
    }

    /// <summary>
    /// Gives a line the reps or hold time and the load the proposal would give this movement (#252). When its
    /// prescription is not that of the movement it replaces (ADR 0035), the reps are those of the new one, and a part
    /// of this movement alone takes its sets and its rest; a superset keeps its own.
    /// </summary>
    private async Task Propose(PartForm part, int line, MovementChoice choice, MovementChoice? old)
    {
        // The other movements of the part: the line still holds the old one after a draw, the new one after a pick.
        var others = Names(part).Where(n => n != choice.Name && n != old?.Name).Select(n => (n, PrescriptionOf(n))).ToList();
        var replaced = old is { IsRest: false } ? old.Name : null;
        var prescription = PrescriptionOf(choice.Name, replaced);
        var before = Target([.. others, replaced is null ? (choice.Name, prescription) : (replaced, PrescriptionOf(replaced))]);
        if (replaced is not null && PrescriptionOf(replaced) != prescription)
        {
            part.AlignReps();
            part.Reps[line] = null;
            part.MoreSets.Where(s => s.Line == line).ToList().ForEach(s => s.Reps = null);
            if (others.Count == 0)
            {
                Dose(part, prescription);
            }
        }

        var movements = await Db.Movements.AsNoTracking().ToListAsync();
        var movement = movements.Single(m => m.Id == choice.Id);
        var seed = Catalogue.Find(movement.NameKey);
        // #361: a regression drawn or picked for a skill in transfer takes the practice of its kind.
        if (RenfoPlanner.PracticeOf(choice.Name, Skills, Types, _progress, Catalogue) is var (practice, practised))
        {
            var isHeld = seed is not null && RenfoPlanner.IsHeld(seed);
            Dose(part, practised);
            part.Reset(line, choice, isHeld || !choice.TakesReps ? null : Number(practised.Reps),
                isHeld ? (Quantity.Code(QuantityUnit.Second), Number(practised.Reps), false) : null, PartView(Parts.IndexOf(part)).DefaultFor);
            part.Description = PracticeText(practice, practised);
            return;
        }

        var held = seed is not null && RenfoPlanner.IsHeld(seed);
        var records = await Db.RepMaxRecords.AsNoTracking().ToListAsync();
        var load = held
            ? Hold(movement, movements, records, await History())
            : Load(movement, movements, records, await History(), prescription);
        var reps = held || !choice.TakesReps ? null : Number(prescription.Reps);
        part.Reset(line, choice, reps, load, PartView(Parts.IndexOf(part)).DefaultFor);
        part.Open[line] |= held && load is { Value: "" };

        // The target written on the part follows, unless the athlete rewrote it.
        var after = Target([.. others, (choice.Name, prescription)]);
        if (before.Length > 0 && after.Length > 0)
        {
            part.Description = part.Description?.Replace(before, after, StringComparison.Ordinal);
        }
    }

    /// <summary>Gives a part the sets and the rest of a prescription. One made of a single block of rounds is then counted in times.</summary>
    private void Dose(PartForm part, Prescription prescription)
    {
        part.Times = Number(prescription.Sets);
        if (part.BlockRounds.Count == 1)
        {
            part.BlockRounds.Clear();
            part.BlockOf.Clear();
        }

        var rest = part.Movements.FindLastIndex(id => Choices.Find(id)?.IsRest == true);
        if (rest >= 0)
        {
            part.AlignReps();
            part.Reps[rest] = PartText.Duration(prescription.RestSeconds);
        }
    }

    /// <summary>A general movement for some minutes, then sets of the movements that work the muscles of the Renfo.</summary>
    private PartForm Warmup(RenfoProposal proposal)
    {
        var muscles = proposal.Movements.SelectMany(name => Seed(name).Muscles.Principal).Distinct();
        var names = WarmupMovements.For(muscles, Catalogue, Area);
        var sets = RenfoPlanner.WarmupSets(names.Count - 1);
        var part = new PartForm { Type = "accessory", Warmup = true, Description = text["Plan.Part.Warmup"].Value };
        foreach (var name in names)
        {
            var line = part.Movements.Count;
            part.Movements.Add(Choices.All.First(m => Movement.KeyOf(m.Name) == Movement.KeyOf(name)).Id.ToString());
            if (line == 0)
            {
                part.Reps.Add(null);
                part.Qty.Add(new QuantityForm { Line = line, Unit = Quantity.Code(QuantityUnit.Minute), Value = Number(WarmupGeneralMinutes) });
                continue;
            }

            var held = RenfoPlanner.IsHeld(Seed(name));
            var (reps, unit, value) = held
                ? ((string?)null, Quantity.Code(QuantityUnit.Second), Number(RenfoPlanner.HoldSeconds))
                : (Number(WarmupReps), (string?)null, (string?)null);
            part.Reps.Add(reps);
            if (held)
            {
                part.Qty.Add(new QuantityForm { Line = line, Unit = unit, Value = value });
            }

            part.MoreSets.AddRange(Enumerable.Range(1, sets - 1).Select(_ => new LineSetForm { Line = line, Reps = reps, Unit = unit, Value = value }));
        }

        return part;
    }

    /// <summary>The names of the movements of a part, the rest left out.</summary>
    private List<string> Names(PartForm part) =>
        [.. part.Movements.Select(Choices.Find).OfType<MovementChoice>().Where(m => !m.IsRest).Select(m => m.Name)];

    /// <summary>
    /// What a part of these movements says: the name of their prescription (« Force », « Base », « Puissance »), then
    /// the reps and hold time to aim for.
    /// </summary>
    private string Target(IReadOnlyList<(string Name, Prescription Prescription)> lines)
    {
        var prescriptions = lines.Select(l => l.Prescription).Distinct().ToList();
        var held = lines.Where(l => Catalogue.Find(Movement.KeyOf(l.Name)) is { } seed && RenfoPlanner.IsHeld(seed)).ToList();
        var reps = lines.Except(held).Select(l => l.Prescription).Distinct().Select(p => p == Prescription.Power
            ? text["Plan.Part.Power", p.Reps].Value
            : text["Plan.Part.Reps", p.MinReps, p.MaxReps].Value);
        var names = prescriptions.Select(p => text[p == Prescription.Power ? "Plan.Part.Type.Power" : p == Prescription.Strength ? "Plan.Part.Type.Strength" : "Plan.Part.Type.Base"].Value);
        var target = string.Join(' ', held.Count > 0 ? reps.Append(text["Plan.Part.Hold", RenfoPlanner.HoldSeconds, RenfoPlanner.MaxHoldSeconds].Value) : reps);
        return text["Plan.Part.Target", string.Join(" + ", names), target].Value;
    }

    /// <summary>
    /// The prescription of a movement (ADR 0035), from the type it works for among the chosen skills; one that no
    /// chosen skill lists works for the type of the movement it replaces. For lifts, every movement works for strength
    /// (ADR 0046). Base for one the catalogue does not hold.
    /// </summary>
    private Prescription PrescriptionOf(string name, string? replaced = null) =>
        Catalogue.Find(Movement.KeyOf(name)) is { } seed
            ? RenfoPlanner.PrescriptionOf(seed, ForLifts ? RenfoType.Strength : RenfoPlanner.TypeOf(name, Skills, Types, replaced), _maxes)
            : Prescription.Base;

    private SeedMovement Seed(string name) => Catalogue.Find(Movement.KeyOf(name))!;

    private static string Number(int value) => value.ToString(CultureInfo.InvariantCulture);
}
