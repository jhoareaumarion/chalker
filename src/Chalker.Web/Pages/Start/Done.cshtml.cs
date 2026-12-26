using Chalker.Domain;
using Chalker.Web.BodyMap;
using Chalker.Web.Data;
using Chalker.Web.Security;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace Chalker.Web.Pages.Start;

/// <summary>
/// The recap of the first arrival (#448, ADR 0044): "Ton carnet est prêt". Everything is derived from what the athlete
/// saved, nothing is stored for it. A skipped step leaves its section out; both skipped lead to the home page.
/// </summary>
[Changes]
internal sealed class DoneModel(ChalkerDbContext db, SkillCatalogue catalogue) : PageModel
{
    /// <summary>One skillset's tile: the skills achieved out of the skillset's total.</summary>
    public sealed record SkillsetTile(string Key, int Achieved, int Total);

    /// <summary>One lift's tile: its 1RM on the recap's date.</summary>
    public sealed record MaxTile(string Slug, string Name, decimal LoadKg);

    public int Achieved { get; private set; }

    /// <summary>The achieved skills no other achieved skill requires; the others are prerequisites.</summary>
    public int Declared { get; private set; }

    public IReadOnlyList<SkillsetTile> Skillsets { get; private set; } = [];

    public DateOnly? On { get; private set; }

    public IReadOnlyList<MaxTile> Maxes { get; private set; } = [];

    public async Task<IActionResult> OnGetAsync(DateOnly? on)
    {
        var progress = await db.SkillProgress(catalogue);
        Achieved = progress.Achieved.Count;
        if (Achieved == 0 && on is null)
        {
            return Redirect("/");
        }

        Declared = catalogue.Level(progress.Achieved).Count();
        Skillsets = [.. catalogue.Skillsets.Select(s => new SkillsetTile(s.Key, s.Skills.Count(k => progress.Achieved.Contains(k.Key)), s.Skills.Count))];
        if (on is { } date)
        {
            var best = await db.RepMaxRecords.AsNoTracking()
                .Where(r => r.Reps == 1 && r.PerformedOn == date)
                .Join(db.Movements.Where(m => m.IsLift), r => r.MovementId, m => m.Id, (r, m) => new { m.Name, r.LoadKg })
                .ToListAsync();
            Maxes = [.. MaxesModel.LiftNames
                .Select(n => (Name: n, Loads: best.Where(b => b.Name == n).Select(b => b.LoadKg).ToList()))
                .Where(l => l.Loads.Count > 0)
                .Select(l => new MaxTile(BodyMapMarkup.Slug(l.Name), l.Name, l.Loads.Max()))];
            if (Maxes.Count > 0)
            {
                On = date;
            }
        }

        return Page();
    }
}
