using Chalker.Domain;
using Chalker.Web.BodyMap;
using Chalker.Web.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace Chalker.Web.Pages.Prs;

/// <summary>
/// « Progrès » (#893, ADR 0059): for each lift with at least two records that have a ratio, those ratios over time,
/// rep count by rep count, then the athlete's weight from the first record listed to the last. It is not in the copies
/// kept on the phone, which carry no weight. It is a tab of the section (ADR 0063): while no lift qualifies it says what
/// fills it; when the athlete hid the weight it has no tab and leads back to the PR board.
/// </summary>
internal sealed class ProgressModel(ChalkerDbContext db, MovementCatalogue catalogue) : PageModel
{
    public sealed record Line(RepMaxRecord Record, decimal WeightKg, decimal Ratio);

    public sealed record Series(int Reps, IReadOnlyList<Line> Lines);

    public sealed record Card(Guid Id, string Name, string? PictogramSlug, IReadOnlyList<Series> Series);

    /// <summary>One card per lift that qualifies, in the order of the PR board.</summary>
    public IReadOnlyList<Card> Cards { get; private set; } = [];

    public IReadOnlyList<(DateOnly Day, decimal Kg)> Curve { get; private set; } = [];

    /// <summary>The days that have a record listed, with their weight.</summary>
    public IReadOnlyList<(DateOnly Day, decimal WeightKg)> Days { get; private set; } = [];

    /// <summary>The lifts that qualify, each with its records that have a ratio.</summary>
    public static IEnumerable<IGrouping<Guid, RepMaxRecord>> Qualifying(IEnumerable<RepMaxRecord> records, WeightOfDay weights) =>
        records.Where(r => weights.On(r.PerformedOn) is not null).GroupBy(r => r.MovementId).Where(g => g.Count() >= 2);

    public async Task<IActionResult> OnGetAsync()
    {
        if (!await WeightBeside.Shown(db, HttpContext))
        {
            return Redirect("/prs");
        }

        if (await WeightBeside.Load(db, HttpContext) is not { } weights)
        {
            return Page();
        }

        var qualifying = Qualifying(await db.RepMaxRecords.AsNoTracking().ToListAsync(), weights).ToDictionary(g => g.Key, g => g.ToList());
        if (qualifying.Count == 0)
        {
            return Page();
        }

        var lifts = await db.Movements.AsNoTracking().Where(m => qualifying.Keys.Contains(m.Id)).ToListAsync();
        // As on the PR board: by family in the catalogue's order, then the lifts without one, each by name.
        var families = MovementCatalogue.Families.ToList();
        Cards =
        [
            .. lifts
                .Select(lift => (Lift: lift, Seeded: lift.IsSeeded ? catalogue.Find(lift.NameKey) : null))
                .OrderBy(x => x.Seeded?.Family is { } family ? families.IndexOf(family) : families.Count)
                .ThenBy(x => x.Lift.NameKey, StringComparer.Ordinal)
                .Select(x => new Card(x.Lift.Id, x.Lift.Name, x.Seeded is null ? null : BodyMapMarkup.Slug(x.Seeded.Name), [.. RepMaxRecord.RepChoices
                    .Select(reps => new Series(reps, [.. qualifying[x.Lift.Id].Where(r => r.Reps == reps)
                        .OrderBy(r => r.PerformedOn).ThenBy(r => r.LoadKg)
                        .Select(r => new Line(r, weights.On(r.PerformedOn)!.Value, weights.RatioOf(r)!.Value))]))
                    .Where(s => s.Lines.Count > 0)])),
        ];

        Days = [.. qualifying.Values.SelectMany(r => r).Select(r => r.PerformedOn).Distinct().Order().Select(day => (day, weights.On(day)!.Value))];
        Curve = weights.Curve(Days[0].Day, Days[^1].Day);
        return Page();
    }
}
