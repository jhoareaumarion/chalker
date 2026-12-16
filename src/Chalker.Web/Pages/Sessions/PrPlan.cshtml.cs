using System.Globalization;
using Chalker.Domain;
using Chalker.Web.BodyMap;
using Chalker.Web.Data;
using Chalker.Web.Operations;
using Chalker.Web.Pages.Prs;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;

namespace Chalker.Web.Pages.Sessions;

/// <summary>
/// The plan of a PR session (#546, ADR 0045): the session form filled with one Force part per lift chosen on
/// <c>/prs/session</c>, in the order of the address (<c>?lift=&lt;movement id&gt;:&lt;reps&gt;</c>), each with its cap and a
/// first set at the load to aim at. The athlete changes what they like, then saves it as a plan, run and validated like any
/// plan (ADR 0029, 0032). Nothing is saved before. Which of the chosen lifts interfere is said on the page. The ramp,
/// the warm-up sets and the chart are #547's.
/// </summary>
internal sealed class PrPlanModel(
    ChalkerDbContext db, Clock clock, MovementCatalogue catalogue, TimeProvider time, DataRequests dataRequests,
    IStringLocalizer<Resources.Prs> prs, IStringLocalizer<Resources.Common> common) : SessionFormModel(db, clock, catalogue, time, dataRequests)
{
    private const string ChoicesUrl = "/prs/session";

    /// <summary>The cap of a Force part in minutes: more for a 1RM and a lift that is dropped, less for the others (ADR 0045).</summary>
    public const int OneRepMaxCapMinutes = 20;

    public const int RepsCapMinutes = 15;

    /// <summary>A chosen lift: what to beat at the rep count, the cap and the figure.</summary>
    public sealed record Pick(Movement Lift, SeedMovement Seed, int Reps, Beat Beat, int CapMinutes, string? Slug);

    /// <summary>Two chosen lifts that interfere.</summary>
    public sealed record Pair(Pick First, Pick Second, Interference Interference);

    public IReadOnlyList<Pick> Picks { get; private set; } = [];

    public IReadOnlyList<Pair> Pairs { get; private set; } = [];

    /// <summary>The picker, with the same lifts ticked at the same rep counts.</summary>
    public string BackUrl => ChoicesUrl + "?" + string.Join('&', Picks.SelectMany(p => new[] { $"lift={p.Lift.Id}", $"reps-{p.Lift.Id}={p.Reps}" }));

    public string Beat(Pick pick) => BeatText.Line(prs, common, pick.Beat, pick.Reps);

    public string Reason(Pair pair) => InterferenceText.Reason(prs, pair.Interference);

    public string Level(Pair pair) => InterferenceText.Of(prs, pair.Interference, pair.Second.Lift.Name);

    public override (string Heading, string Submit) Texts => ("Plan.Form.Title", "Plan.Submit");

    public override bool Planning => true;

    public override string? CancelUrl => "/prs";

    /// <summary>A proposal: it is posted to the page itself and never queued (ADR 0025).</summary>
    public override bool Proposing => true;

    public async Task<IActionResult> OnGetAsync([FromQuery(Name = "lift")] List<string> lift)
    {
        await Prepare();
        if (!await Choose(lift))
        {
            return Redirect(ChoicesUrl);
        }

        Date = LocalNow;
        Propose();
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
            return Page();
        }

        var session = Session.Create(input, Now);
        Db.Sessions.Add(session);
        await Db.SaveChangesAsync();
        return await ShowSession(session);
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
            picks.Add(new Pick(lift, seed, reps, Prs.Beat.Of(lift, reps, lifts, records, Catalogue, Today), cap, BodyMapMarkup.Slug(seed.Name)));
        }

        Picks = picks;
        Pairs = [.. picks.SelectMany((first, i) => picks.Skip(i + 1).Select(second => (first, second, Interference: LiftInterference.Between(first.Seed, second.Seed))))
            .Where(p => p.Interference is not null).Select(p => new Pair(p.first, p.second, p.Interference!))];
        return true;
    }

    /// <summary>One Force part per lift, with its cap and one set of the chosen reps at the load to aim at (#547 gives the ramp).</summary>
    private void Propose() => Parts = [.. Picks.Select(pick => new PartForm
    {
        Type = "strength",
        Lifts = [pick.Lift.Id.ToString()],
        ForceCapMin = pick.CapMinutes.ToString(CultureInfo.InvariantCulture),
        Sets = [new SetForm { Lift = 0, Reps = pick.Reps.ToString(CultureInfo.InvariantCulture), Load = PartForm.Number(pick.Beat.Target) }],
    })];
}
