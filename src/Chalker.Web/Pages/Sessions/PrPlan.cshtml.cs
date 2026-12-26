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
/// The plan of a PR session (#546, ADR 0045): the summary of the steps (#821, ADR 0056), or the long form without script and at <c>form=full</c>, filled with one Force part per lift chosen on
/// <c>/prs/session</c>, in the order of the address (<c>?lift=&lt;movement id&gt;:&lt;reps&gt;</c>), each with its cap and a
/// ramp, attempts and target of <see cref="PrAttempts"/> (#547), drawn as a chart and folded as tiles. The athlete changes
/// what they like, then saves it as a plan, run and validated like any plan (ADR 0029, 0032). Nothing is saved before.
/// Which of the chosen lifts interfere is said on the page. A strength lift with nothing to estimate from is flagged as a first-PR search (#571): the run chooses its sets after the first.
/// </summary>
[Changes]
internal sealed class PrPlanModel(
    ChalkerDbContext db, Clock clock, MovementCatalogue catalogue, TimeProvider time, DataRequests dataRequests, ChalkerSettings settings, MovementAliases aliases, PartText text,
    IStringLocalizer<Resources.Prs> prs, IStringLocalizer<Resources.Sessions> words, IStringLocalizer<Resources.Common> common) : FilledFormModel(db, clock, catalogue, time, dataRequests, aliases, text)
{
    private const string ChoicesUrl = "/prs/session";

    /// <summary>The cap of a Force part in minutes: more for a 1RM and a lift that is dropped, less for the others (ADR 0045).</summary>
    public const int OneRepMaxCapMinutes = 20;

    public const int RepsCapMinutes = 15;

    /// <summary>A chosen lift: what to beat at the rep count, its sets, the cap and the figure.</summary>
    public sealed record Pick(Movement Lift, SeedMovement Seed, int Reps, Beat Beat, PrAttempt Attempt, int CapMinutes, string? Slug, WeightSincePr? Weight);

    /// <summary>What the card of a lift shows: its place in the long form, where the first has its sets open, or null on the summary.</summary>
    public sealed record LiftCard(PrPlanModel Page, Pick Pick, int? Index);

    /// <summary>Two chosen lifts that interfere.</summary>
    public sealed record Pair(Pick First, Pick Second, Interference Interference);

    public IReadOnlyList<Pick> Picks { get; private set; } = [];

    public IReadOnlyList<Pair> Pairs { get; private set; } = [];

    /// <summary>The picker, with the same lifts ticked at the same rep counts.</summary>
    public string BackUrl => ChoicesUrl + "?" + string.Join('&', Picks.SelectMany(p => new[] { $"lift={p.Lift.Id}", $"reps-{p.Lift.Id}={p.Reps}" }));

    public string Beat(Pick pick) => BeatText.Line(prs, common, pick.Beat, pick.Reps);

    /// <summary>A tile of the sets of a lift, as the session view draws them: a set, or the rest before the next.</summary>
    public sealed record SetTile(bool Rest, string Name, string Scheme, SetEffortView? Effort, string? Tag, bool Target);

    /// <summary>The sets of the plan as tiles, the rests between them as tiles too.</summary>
    public IReadOnlyList<SetTile> Tiles(Pick pick) => Tiles(pick.Attempt, pick.Lift.Name, pick.Attempt.Max?.LoadKg, EffortOf.Max, prs);

    /// <summary>The sets of an attempt as tiles, the rests between them as tiles too, with the share of <paramref name="maxKg"/> of each set when there is one; also the Force part of a Renfo for a lift PR (ADR 0046).</summary>
    public static IReadOnlyList<SetTile> Tiles(PrAttempt attempt, string lift, decimal? maxKg, EffortOf basis, IStringLocalizer<Resources.Prs> prs)
    {
        var sets = attempt.PlanSets.ToList();
        var tiles = new List<SetTile>();
        for (var i = 0; i < sets.Count; i++)
        {
            var set = sets[i];
            var tag = set.Kind switch
            {
                PrSetKind.Warmup => prs["Plan.Tag.Warmup"].Value,
                PrSetKind.Target => prs["Plan.Tag.Target"].Value,
                PrSetKind.Extra => prs["Plan.Tag.Extra"].Value,
                _ => null,
            };
            tiles.Add(new(false, lift, $"{set.Reps} × {Kg(set.LoadKg)} kg", maxKg is { } max ? SetEffortView.Of(set.Reps, set.LoadKg, max, basis) : null, tag, set.Kind == PrSetKind.Target));
            if (i < sets.Count - 1)
            {
                tiles.Add(new(true, prs["Plan.Rest"].Value, Rest(set.RestSeconds, prs), null, null, false));
            }
        }

        return tiles;
    }

    public string Legend(Pick pick) => PrChart.Legend(pick.Attempt, prs).ToString()!;

    /// <summary>Where an estimate comes from: another lift, or the athlete's own record at another rep count.</summary>
    public string EstimateFrom(Pick pick) => pick.Attempt.Estimate is { FromAnotherLift: true } other
        ? prs["Plan.Estimate.Lift", pick.Reps, other.From.Name].Value
        : prs["Plan.Estimate.Own", pick.Reps, pick.Attempt.Estimate!.FromReps].Value;

    public static string Kg(decimal kg) => kg.ToString("0.##", CultureInfo.CurrentCulture);

    private static string Rest(int seconds, IStringLocalizer<Resources.Prs> prs) => seconds % 60 == 0 ? prs["Plan.Rest.Min", seconds / 60].Value : seconds < 60 ? prs["Plan.Rest.Sec", seconds].Value : prs["Plan.Rest.MinSec", seconds / 60, seconds % 60].Value;

    public string Chart(Pick pick) => PrChart.Render(pick.Attempt, pick.Lift.Name, prs).ToString()!;

    public string Reason(Pair pair) => InterferenceText.Reason(prs, pair.Interference);

    public string Level(Pair pair) => InterferenceText.Of(prs, pair.Interference, pair.Second.Lift.Name);

    public override (string Heading, string Submit) Texts => ("Plan.Form.Title", "Plan.Submit");

    public override bool Planning => true;

    public override string? CancelUrl => "/prs";

    public override string FormBackUrl => BackUrl;

    /// <summary>The long form is shown, not the steps.</summary>
    public bool Full { get; private set; }

    public override string FullUrl => $"{Request.Path}{Request.QueryString.Add("form", "full")}";

    public override string? Basis => "_PrBasis";

    /// <summary>A proposal: it is posted to the page itself and never queued (ADR 0025).</summary>
    public override bool Proposing => true;

    public async Task<IActionResult> OnGetAsync([FromQuery(Name = "lift")] List<string> lift, string? form = null)
    {
        await Prepare();
        if (!await Choose(lift))
        {
            return Redirect(ChoicesUrl);
        }

        Date = LocalNow;
        Parts = Proposal();
        await ShowSteps();
        Full = form == "full" || SessionJson is null;
        return Page();
    }

    public async Task<IActionResult> OnPostAsync([FromQuery(Name = "lift")] List<string> lift)
    {
        await Prepare();
        if (!await Choose(lift))
        {
            return GoTo(ChoicesUrl);
        }

        if (await Submit() is not { } input)
        {
            // The answer to a refused post is the form it came from.
            Full = Steps is null;
            await ShowSteps();
            return Page();
        }

        var session = Session.Create(input, Now);
        Db.Sessions.Add(session);
        await Db.SaveChangesAsync();
        return ShowSession(session);
    }

    /// <summary>The card of a lift whose sets the athlete changed (ADR 0056): the part as the script holds it, alone. Nothing is saved.</summary>
    public async Task<IActionResult> OnPostLiftAsync([FromQuery(Name = "lift")] List<string> lift)
    {
        await Prepare();
        if (!await Choose(lift) || PlanOf(Parts)?.Parts is not [StrengthPart force] || force.LiftIds() is not [var id] || Picks.FirstOrDefault(p => p.Lift.Id == id) is not { } pick)
        {
            return BadRequest();
        }

        var sets = force.Sets.OrderBy(s => s.Position).Select(s => ((int)s.Reps, s.LoadKg, s.IsWarmup)).ToList();
        return Partial("_LiftCard", new LiftCard(this, pick with { Attempt = PrAttempts.With(pick.Attempt, pick.Seed, sets, settings.WarmupEnabled) }, null));
    }

    private async Task ShowSteps()
    {
        await LoadMaxes(Today);
        Title = words["Filled.Pr"];
        SessionJson = JsonOf(Proposal(), null, "edit", words["Filled.Pr.Eyebrow"]);
    }

    /// <summary>
    /// The lifts of the address: 1 to 3 different seeded lifts, each at a rep count it allows (1 only for a lift that is
    /// dropped). False for anything else, which leads back to the choices.
    /// </summary>
    private async Task<bool> Choose(List<string> asked)
    {
        if (asked.Count is 0 or > SessionModel.MaxLifts)
        {
            return false;
        }

        var lifts = await Db.Movements.AsNoTracking().Where(m => m.IsLift).ToListAsync();
        var records = await Db.RepMaxRecords.AsNoTracking().ToListAsync();
        var weights = await WeightBeside.Load(Db, HttpContext);
        var picks = new List<Pick>();
        foreach (var item in asked)
        {
            var parts = item.Split(':');
            if (parts.Length != 2 || !Guid.TryParse(parts[0], out var id) || !int.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out var reps)
                || lifts.FirstOrDefault(m => m.Id == id && m.IsSeeded) is not { } lift || Catalogue.Find(lift.NameKey) is not { IsLift: true } seed
                || !RepMaxRecord.RepChoices.Contains(reps) || seed.Drop && reps != 1 || picks.Any(p => p.Lift.Id == id))
            {
                return false;
            }

            var cap = reps == 1 || seed.Drop ? OneRepMaxCapMinutes : RepsCapMinutes;
            var attempt = PrAttempts.For(lift, seed, reps, lifts, records, Catalogue, Today);
            var weight = weights is not null && attempt.Pr is { } pr
                ? WeightSincePr.Of(weights, pr, records.Where(r => r.MovementId == id && r.Reps == reps), Today)
                : null;
            picks.Add(new Pick(lift, seed, reps, Prs.Beat.Of(lift, reps, lifts, records, Catalogue, Today), attempt, cap, BodyMapMarkup.Slug(seed.Name), weight));
        }

        Picks = picks;
        Pairs = [.. picks.SelectMany((first, i) => picks.Skip(i + 1).Select(second => (first, second, Interference: LiftInterference.Between(first.Seed, second.Seed))))
            .Where(p => p.Interference is not null).Select(p => new Pair(p.first, p.second, p.Interference!))];
        return true;
    }

    /// <summary>
    /// One Force part per lift, with its cap and the sets of its attempt, the warm-up ones flagged when the feature is on
    /// (ADR 0045). The rests and the examples of a first-PR search are not sets.
    /// </summary>
    private List<PartForm> Proposal() => [.. Picks.Select(pick => new PartForm
    {
        Type = "strength",
        FirstPrSearch = pick.Attempt.Basis == PrBasis.FirstPr && !pick.Attempt.Drop,
        Lifts = [pick.Lift.Id.ToString()],
        ForceCapMin = pick.CapMinutes.ToString(CultureInfo.InvariantCulture),
        Sets = [.. pick.Attempt.PlanSets.Select(set => new SetForm
        {
            Lift = 0,
            Reps = set.Reps.ToString(CultureInfo.InvariantCulture),
            Load = PartForm.Number(set.LoadKg),
            Warmup = settings.WarmupEnabled && set.Kind == PrSetKind.Warmup,
        })],
    })];
}
