using Chalker.Domain;
using Chalker.Web.Auth;
using Chalker.Web.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace Chalker.Web.Pages.Lifts;

/// <summary>
/// One lift (#36): its muscle card, then the athlete's records for one rep count with their PR marks,
/// and, after a save (#28), what the saved record means. <c>?saved=</c> names one of the athlete's own
/// records: another athlete's, or an unknown one, is not found.
/// </summary>
internal sealed class LiftModel(ChalkerDbContext db, Clock clock, MovementCatalogue catalogue) : PageModel
{
    /// <summary>A record of the history: <see cref="Gain"/> only for a PR at its date that is not the first.</summary>
    public sealed record HistoryRow(RepMaxRecord Record, bool IsCurrentPr, bool IsPastPr, decimal? Gain, string? SessionUrl = null);

    public string Name { get; private set; } = "";

    public Guid Id { get; private set; }

    /// <summary>Only for a seeded lift (ADR 0013).</summary>
    public MuscleLevels? Muscles { get; private set; }

    public int Reps { get; private set; }

    public IReadOnlyList<HistoryRow> History { get; private set; } = [];

    public RepMaxRecord? Saved { get; private set; }

    public EntryOutcome? Outcome { get; private set; }

    public DateOnly Today { get; private set; }

    /// <summary>The athlete just added this lift (#27): shown only to its author, right after adding.</summary>
    public bool JustAdded { get; private set; }

    public async Task<IActionResult> OnGetAsync(Guid id, Guid? saved, int? reps, bool added = false)
    {
        var lift = await db.Movements.AsNoTracking().SingleOrDefaultAsync(m => m.Id == id && m.IsLift);
        if (lift is null)
        {
            return NotFound();
        }

        Id = lift.Id;
        Name = lift.Name;
        JustAdded = added && lift.CreatedByAthleteId is { } author && author == User.AthleteId();
        Muscles = lift.IsSeeded ? catalogue.Find(lift.NameKey)?.Muscles : null;
        Today = await clock.Today();
        Reps = reps is { } r && RepMaxRecord.RepChoices.Contains(r) ? r : RepMaxRecord.RepChoices[0];

        if (saved is not null)
        {
            Saved = await db.RepMaxRecords.AsNoTracking().SingleOrDefaultAsync(x => x.Id == saved && x.MovementId == id);
            if (Saved is null)
            {
                return NotFound();
            }

            Reps = Saved.Reps;
        }

        var records = await db.RepMaxRecords.AsNoTracking().Where(x => x.MovementId == id && x.Reps == Reps).ToListAsync();
        if (Saved is not null)
        {
            Outcome = PrRules.OnEntry(Saved, records);
        }

        var prs = PrRules.PrsAtTheirDate(records);
        var history = new List<HistoryRow>();
        foreach (var (x, i) in PrRules.DisplayOrder(records).Select((x, i) => (x, i)))
        {
            // The session an automatic PR comes from (#545).
            var from = x.SessionId is { } sessionId ? await db.Sessions.AsNoTracking().SingleOrDefaultAsync(s => s.Id == sessionId) : null;
            history.Add(new(x, IsCurrentPr: i == 0, IsPastPr: i > 0 && prs.ContainsKey(x.Id), Gain: prs.GetValueOrDefault(x.Id), SessionUrl: from is null ? null : await Sessions.IndexModel.CardUrl(db, from)));
        }

        History = history;
        return Page();
    }
}
