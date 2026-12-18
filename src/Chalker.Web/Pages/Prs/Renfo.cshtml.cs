using System.Globalization;
using Chalker.Domain;
using Chalker.Web.BodyMap;
using Chalker.Web.Data;
using Chalker.Web.Pages.Sessions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;

namespace Chalker.Web.Pages.Prs;

/// <summary>
/// The first step of a Renfo for a lift PR (#530, ADR 0046): the lifts offered for a Renfo (those with supports) as
/// tiles, one group per family, of which the athlete takes 1 or 2. Every lift can be taken: one without a record starts from
/// an estimate from another lift or from a base for a beginner (#681, <see cref="LiftStart"/>), and its tile says which. Each tile says which other lifts it interferes with, as on the picker of a PR
/// session (<see cref="SessionModel"/>), whose script this page shares; nothing is refused for it. A GET form: a
/// complete choice leads to the plan page, with the lifts in the address.
/// </summary>
internal sealed class RenfoModel(ChalkerDbContext db, MovementCatalogue catalogue, Clock clock, CurrentAthlete athlete, IStringLocalizer<Resources.Prs> t, IStringLocalizer<Resources.Common> common) : PageModel
{
    public const string PlanStep = "plan";

    /// <summary>
    /// A lift of the picker. <see cref="Strong"/> and <see cref="Moderate"/> are the ids of the lifts it interferes with,
    /// <see cref="Why"/> the sentence for each; <see cref="Note"/> the sign of its tile, <see cref="CardTag"/> that of its card
    /// and <see cref="Max"/> what the card says of the 1RM the renfo starts from.
    /// </summary>
    public sealed record Tile(Guid Id, string Name, string? Slug, string Keywords, LiftTagView Note, bool Checked, LiftTagView CardTag, string Max, bool TechniqueLimited, IReadOnlyList<Guid> Strong, IReadOnlyList<Guid> Moderate, IReadOnlyDictionary<Guid, string> Why);

    /// <summary>A family of lifts, by its key (the title is that key, capitalised).</summary>
    public sealed record Family(string Key, IReadOnlyList<Tile> Tiles);

    public IReadOnlyList<Family> Families { get; private set; } = [];

    public int Total => Families.Sum(f => f.Tiles.Count);

    public int Chosen => Families.Sum(f => f.Tiles.Count(x => x.Checked));

    /// <summary>The choice just submitted breaks a rule.</summary>
    public bool Refused { get; private set; }

    public static string WhyJson(Tile tile) => SessionModel.WhyJson(tile.Why);

    public async Task<IActionResult> OnGetAsync([FromQuery(Name = "lift")] List<string> lift, string? step)
    {
        var today = DateOnly.FromDateTime((await clock.Now()).DateTime);
        var movements = await db.Movements.AsNoTracking().Where(m => m.IsLift).ToListAsync();
        var records = await db.RepMaxRecords.AsNoTracking().ToListAsync();
        var sex = await db.Athletes.AsNoTracking().Where(a => a.Id == athlete.Id).Select(a => a.Sex).SingleAsync();
        var offered = catalogue.All.Where(s => s.IsLift && s.SupportedBy.Count > 0)
            .Select(s => (Seed: s, Movement: movements.FirstOrDefault(m => m.IsSeeded && m.NameKey == Movement.KeyOf(s.Name))))
            .Where(l => l.Movement is not null)
            .ToList();
        var chosen = offered.Where(l => lift.Contains(l.Movement!.Id.ToString())).ToList();

        Families = [.. MovementCatalogue.Families.Select(family => new Family(family, [.. offered.Where(l => l.Seed.Family == family).Select(l =>
        {
            var (seed, movement) = (l.Seed, l.Movement!);
            var others = offered.Where(o => o.Movement!.Id != movement.Id).Select(o => (o.Movement, Interference: LiftInterference.Between(seed, o.Seed))).Where(o => o.Interference is not null).ToList();
            var max = LiftStart.Of(movement, movements, records, catalogue, today, sex)!;
            return new Tile(movement.Id, movement.Name, BodyMapMarkup.Slug(seed.Name), SessionModel.Keywords(t, seed),
                Note(movement, movements, records, max, today), chosen.Any(c => c.Movement!.Id == movement.Id), CardTag(max), MaxLine(seed, max),
                seed.TechniqueLimited,
                [.. others.Where(o => o.Interference!.Level == InterferenceLevel.Strong).Select(o => o.Movement!.Id)],
                [.. others.Where(o => o.Interference!.Level == InterferenceLevel.Moderate).Select(o => o.Movement!.Id)],
                others.ToDictionary(o => o.Movement!.Id, o => InterferenceText.Why(t, o.Interference!, o.Movement!.Name)));
        })])).Where(f => f.Tiles.Count > 0)];

        if (step != PlanStep)
        {
            return Page();
        }

        // 1 or 2 different lifts of the picker (ADR 0046): else back to the choices, which keep what was ticked.
        if (chosen.Count != lift.Count || RenfoPlanner.ChooseLifts([.. chosen.Select(l => l.Seed.Name)], catalogue) is null)
        {
            Refused = true;
            return Page();
        }

        // In the order of the address, which is the order the athlete wrote it in.
        return Redirect("/sessions/plan?" + string.Join('&', lift.Select(id => $"lift={id}")));
    }

    /// <summary>
    /// What the tile says of the lift: its PR (1RM, else 3RM, else 5RM), a 1RM estimated from another lift, or the
    /// starting base of a lift with neither (#681).
    /// </summary>
    private LiftTagView Note(Movement movement, IReadOnlyList<Movement> lifts, IReadOnlyList<RepMaxRecord> records, LiftStartMax max, DateOnly today)
    {
        foreach (var reps in RepMaxRecord.RepChoices)
        {
            if (Beat.Of(movement, reps, lifts, records, catalogue, today) is { Kind: BeatKind.Pr } pr)
            {
                return new(LiftSign.Pr, reps == 1 ? Kg(pr.LoadKg) : t["Session.Tile.PrReps", BeatText.Kg(pr.LoadKg), reps].Value);
            }
        }

        return CardTag(max);
    }

    /// <summary>The sign of the 1RM the renfo starts from: a PR, an estimate or a base, with its load.</summary>
    private LiftTagView CardTag(LiftStartMax max) =>
        new(max.Kind == LiftStartKind.Base ? LiftSign.Start : max.IsRecord ? LiftSign.Pr : LiftSign.Estimate, Kg(max.Kind == LiftStartKind.Base ? max.LoadKg : SetEffortView.Rounded(max.LoadKg)));

    private string Kg(decimal kg) => t["Renfo.Tag.Kg", BeatText.Kg(kg)].Value;

    /// <summary>What the card of a chosen lift says of the 1RM the renfo starts from, and the share of it.</summary>
    private string MaxLine(SeedMovement seed, LiftStartMax max)
    {
        var share = (int)Math.Round((seed.Drop ? Prescription.DropLift : Prescription.Lift).LoadShare * 100);
        var kg = BeatText.Kg(max.Kind == LiftStartKind.Base ? max.LoadKg : SetEffortView.Rounded(max.LoadKg));
        return max switch
        {
            { Kind: LiftStartKind.Base } => t["Renfo.Max.Start", kg, share].Value,
            { From: { } from } => t["Renfo.Max.Lift", kg, from, share].Value,
            { Own: { Source: OneRepMaxSource.Recorded } own } => t["Renfo.Max", kg, own.Record.PerformedOn.ToString(common["Date.Short"], CultureInfo.CurrentCulture), share].Value,
            _ => t["Renfo.Max.Own", kg, max.Own!.Source == OneRepMaxSource.FromThreeRepMax ? 3 : 5, share].Value,
        };
    }
}
