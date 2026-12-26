using System.Globalization;
using System.Text.Json;
using Chalker.Domain;
using Chalker.Web.BodyMap;
using Chalker.Web.Data;
using Chalker.Web.Security;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;

namespace Chalker.Web.Pages.Prs;

/// <summary>
/// The first step of a PR session (#546, ADR 0045): the seeded lifts as tiles, one group per family, of which the
/// athlete takes 1 to 3 with the rep count to attempt for each. Each tile says which other lifts it interferes with,
/// by level, and a mark when it is worth retesting (#623); the first-party script shows that for the lifts chosen as they are chosen. A GET form: a complete choice
/// leads to the plan page, with the lifts in the address.
/// </summary>
[Changes]
internal sealed class SessionModel(ChalkerDbContext db, MovementCatalogue catalogue, Clock clock, IStringLocalizer<Resources.Prs> t, IStringLocalizer<Resources.Common> common) : PageModel
{
    /// <summary>The most lifts of a PR session.</summary>
    public const int MaxLifts = 3;

    private static readonly int[] DropReps = [1];

    public const string PlanStep = "plan";

    /// <summary>A rep count of a lift to choose, with what its load to beat says.</summary>
    public sealed record RepOption(int Reps, string Beat, bool Checked);

    /// <summary>A lift of the picker. <see cref="Strong"/> and <see cref="Moderate"/> are the ids of the lifts it interferes with, <see cref="Why"/> the sentence for each.</summary>
    public sealed record Tile(Guid Id, string Name, string? Slug, string Keywords, string Note, bool Checked, IReadOnlyList<Guid> Strong, IReadOnlyList<Guid> Moderate, IReadOnlyDictionary<Guid, string> Why, IReadOnlyList<RepOption> Reps, IReadOnlyList<(int Reps, int Months)> Retest)
    {
        /// <summary>The tile is marked: the lift has a PR to retest (#623).</summary>
        public bool IsRetest => Retest.Count > 0;
    }

    /// <summary>A family of lifts, by its key (the title is that key, capitalised).</summary>
    public sealed record Family(string Key, IReadOnlyList<Tile> Tiles);

    public IReadOnlyList<Family> Families { get; private set; } = [];

    public int Total => Families.Sum(f => f.Tiles.Count);

    public int Chosen => Families.Sum(f => f.Tiles.Count(x => x.Checked));

    /// <summary>The choice just submitted breaks a rule.</summary>
    public bool Refused { get; private set; }

    public static string WhyJson(Tile tile) => WhyJson(tile.Why);

    /// <summary>The sentence of each lift a tile interferes with, by lift id, for the script (also of the Renfo picker, #530).</summary>
    public static string WhyJson(IReadOnlyDictionary<Guid, string> why) => JsonSerializer.Serialize(why.ToDictionary(w => w.Key.ToString(), w => w.Value));

    public async Task<IActionResult> OnGetAsync([FromQuery(Name = "lift")] List<string> lift, string? step)
    {
        var today = DateOnly.FromDateTime((await clock.Now()).DateTime);
        var movements = await db.Movements.AsNoTracking().Where(m => m.IsLift).ToListAsync();
        var records = await db.RepMaxRecords.AsNoTracking().ToListAsync();
        var seeded = catalogue.All.Where(s => s.IsLift)
            .Select(s => (Seed: s, Movement: movements.FirstOrDefault(m => m.IsSeeded && m.NameKey == Movement.KeyOf(s.Name))))
            .Where(l => l.Movement is not null)
            .ToList();
        var retests = (await RetestCandidates.Load(db, catalogue, today)).GroupBy(c => c.LiftId)
            .ToDictionary(g => g.Key, g => (IReadOnlyList<(int Reps, int Months)>)[.. g.OrderBy(c => c.Reps).Select(c => (c.Reps, RetestCandidates.Months(c, today)))]);
        var chosen = seeded.Where(l => lift.Contains(l.Movement!.Id.ToString())).ToList();
        var repsOf = chosen.ToDictionary(l => l.Movement!.Id, l => Request.Query.TryGetValue($"reps-{l.Movement!.Id}", out var r) && int.TryParse(r, NumberStyles.None, CultureInfo.InvariantCulture, out var n) ? n : 1);

        Families = [.. MovementCatalogue.Families.Select(family => new Family(family, [.. seeded.Where(l => l.Seed.Family == family).Select(l =>
        {
            var (seed, movement) = (l.Seed, l.Movement!);
            var others = seeded.Where(o => o.Movement!.Id != movement.Id).Select(o => (o.Movement, Interference: LiftInterference.Between(seed, o.Seed))).Where(o => o.Interference is not null).ToList();
            var retest = retests.GetValueOrDefault(movement.Id) ?? [];
            // Without a rep count in the address, the lowest to retest, else 1 (#623).
            var fallback = retest.Count > 0 ? retest[0].Reps : 1;
            var allowed = seed.Drop ? DropReps : RepMaxRecord.RepChoices.ToArray();
            return new Tile(movement.Id, movement.Name, BodyMapMarkup.Slug(seed.Name), Keywords(t, seed),
                Note(movement, movements, records, today), repsOf.ContainsKey(movement.Id),
                [.. others.Where(o => o.Interference!.Level == InterferenceLevel.Strong).Select(o => o.Movement!.Id)],
                [.. others.Where(o => o.Interference!.Level == InterferenceLevel.Moderate).Select(o => o.Movement!.Id)],
                others.ToDictionary(o => o.Movement!.Id, o => InterferenceText.Why(t, o.Interference!, o.Movement!.Name)),
                [.. allowed.Select(reps => new RepOption(reps, BeatText.Line(t, common, Beat.Of(movement, reps, movements, records, catalogue, today), reps), reps == (repsOf.TryGetValue(movement.Id, out var asked) && allowed.Contains(asked) ? asked : fallback)))], retest);
        })])).Where(f => f.Tiles.Count > 0)];

        if (step != PlanStep)
        {
            return Page();
        }

        // 1 to 3 different lifts of the picker, each at a rep count it allows (ADR 0045): else back to the choices, which keep what was ticked.
        var allowedReps = chosen.ToDictionary(l => l.Movement!.Id, l => l.Seed.Drop ? DropReps : RepMaxRecord.RepChoices.ToArray());
        if (chosen.Count is 0 or > MaxLifts || chosen.Count != lift.Count || chosen.Any(l => !allowedReps[l.Movement!.Id].Contains(repsOf[l.Movement.Id])))
        {
            Refused = true;
            return Page();
        }

        // In the order of the address, which is the order the athlete wrote it in.
        var ordered = lift.Select(id => chosen.First(l => l.Movement!.Id.ToString() == id).Movement!);
        return Redirect("/sessions/plan/pr?" + string.Join('&', ordered.Select(m => $"lift={m.Id}:{repsOf[m.Id]}")));
    }

    /// <summary>What the tile says of the lift: its PR (1RM, else 3RM, else 5RM), an estimate, or that it has none.</summary>
    private string Note(Movement movement, IReadOnlyList<Movement> lifts, IReadOnlyList<RepMaxRecord> records, DateOnly today)
    {
        foreach (var reps in RepMaxRecord.RepChoices)
        {
            if (Beat.Of(movement, reps, lifts, records, catalogue, today) is { Kind: BeatKind.Pr } pr)
            {
                return t[reps == 1 ? "Session.Tile.Pr" : "Session.Tile.PrReps", BeatText.Kg(pr.LoadKg), reps].Value;
            }
        }

        return Beat.Of(movement, 1, lifts, records, catalogue, today) is { Kind: BeatKind.Estimate } estimate
            ? t["Session.Tile.Estimate", BeatText.Kg(estimate.LoadKg)].Value
            : t["Session.Tile.None"].Value;
    }

    /// <summary>The words the search finds a lift by, besides its name: those of its pattern.</summary>
    public static string Keywords(IStringLocalizer<Resources.Prs> t, SeedMovement seed) => $"{seed.Name} {seed.Family} {(seed.Pattern is { } p ? t[$"Session.Keywords.{p}"].Value : "")}";
}
