using Chalker.Domain;
using Chalker.Web.BodyMap;
using Chalker.Web.Data;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace Chalker.Web.Pages.Prs;

/// <summary>
/// The PR board (#35): the athlete's current 1RM, 3RM and 5RM per lift, one card per family in the
/// catalogue's order, then "Autres lifts" for lifts athletes added.
/// </summary>
internal sealed class IndexModel(ChalkerDbContext db, MovementCatalogue catalogue, Clock clock) : PageModel
{
    public sealed record Row(Guid Id, string Name, string? PictogramSlug, IReadOnlyList<RepMaxRecord?> Prs, LiftPrsToAttempt? Try = null)
    {
        /// <summary>The PR to attempt at a rep count, if any (#874).</summary>
        public PrToAttempt? TryAt(int reps) => Try?.Attempts.FirstOrDefault(a => a.Reps == reps);

        /// <summary>The set the line under the cells names: the newest one, the lowest rep count among equals.</summary>
        public PrSourceSet? TrySource => Try?.Attempts.OrderByDescending(a => a.Source.On).ThenBy(a => a.Reps).First().Source;
    }

    /// <summary>A card: the family key, or null for "Autres lifts".</summary>
    public sealed record Group(string? Family, IReadOnlyList<Row> Rows);

    public IReadOnlyList<Group> Groups { get; private set; } = [];

    /// <summary>The PRs found in sessions saved before the automatic PRs, still to add or ignore (#545).</summary>
    public int Offers { get; private set; }

    /// <summary>« Progrès » is offered: at least one lift has something to show there (#893).</summary>
    public bool HasProgress { get; private set; }

    public async Task OnGetAsync()
    {
        Offers = await OffersModel.Count(db);
        var records = await db.RepMaxRecords.AsNoTracking().ToListAsync();
        var liftIds = records.Select(r => r.MovementId).Distinct().ToList();
        var lifts = await db.Movements.AsNoTracking().Where(m => liftIds.Contains(m.Id)).ToListAsync();
        HasProgress = await WeightBeside.Load(db, HttpContext) is { } weights && ProgressModel.Qualifying(records, weights).Any();
        var attempts = (await PrAttemptsReader.Load(db, catalogue, await clock.Today())).Lifts.ToDictionary(l => l.LiftId);

        var rows = lifts.Select(lift =>
        {
            // Family and pictogram only for a movement the seed holds (ADR 0013, ADR 0040): a lift an athlete added
            // has neither until the seed completes it.
            var seeded = lift.IsSeeded ? catalogue.Find(lift.NameKey) : null;
            var ofLift = records.Where(r => r.MovementId == lift.Id).ToList();
            var prs = RepMaxRecord.RepChoices.Select(reps => PrRules.CurrentPr(ofLift.Where(r => r.Reps == reps))).ToList();
            return (Family: seeded?.Family, Row: new Row(lift.Id, lift.Name, seeded is null ? null : BodyMapMarkup.Slug(seeded.Name), prs, attempts.GetValueOrDefault(lift.Id)), lift.NameKey);
        }).ToList();

        Groups = [.. MovementCatalogue.Families.Cast<string?>().Append(null)
            .Select(family => new Group(family, [.. rows.Where(r => r.Family == family).OrderBy(r => r.NameKey, StringComparer.Ordinal).Select(r => r.Row)]))
            .Where(g => g.Rows.Count > 0)];
    }
}
