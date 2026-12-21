using System.Globalization;
using Chalker.Domain;
using Chalker.Web.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;

namespace Chalker.Web.Pages.Profile;

/// <summary>
/// The body composition received from Withings (#833, ADR 0058): the latest weigh-in that has one, then each mass over
/// the last 90 days, with the values behind a fold. An estimate of the scale: no level, no target, no advice.
/// </summary>
internal sealed class CompositionModel(ChalkerDbContext db, Clock clock, IStringLocalizer<Resources.Profile> t, IStringLocalizer<Resources.Common> common) : PageModel
{
    /// <summary>The weigh-ins that brought a body composition, newest first; not one the athlete deleted.</summary>
    public static IOrderedQueryable<BodyWeight> Latest(ChalkerDbContext db) =>
        WeightsModel.NewestFirst(db.BodyWeights.AsNoTracking().Where(w => w.FatMassKg != null || w.MuscleMassKg != null));

    /// <summary>What the row of Profil says: the masses of the latest weigh-in that has them.</summary>
    public static string Summary(BodyWeight weighIn, IStringLocalizer<Resources.Profile> t) => (weighIn.FatMassKg, weighIn.MuscleMassKg) switch
    {
        ({ } fat, { } muscle) => t["Composition.Summary", MeasureField.Kg(fat), MeasureField.Kg(muscle)].Value,
        ({ } fat, null) => t["Composition.Summary.Fat", MeasureField.Kg(fat)].Value,
        _ => t["Composition.Summary.Muscle", MeasureField.Kg(weighIn.MuscleMassKg)].Value,
    };

    public BodyWeight Last { get; private set; } = null!;

    /// <summary>The weigh-ins of the last 90 days that have a composition, newest first.</summary>
    public IReadOnlyList<BodyWeight> Recent { get; private set; } = [];

    /// <summary>The charts drawn, each with its title: a mass with fewer than two values has none.</summary>
    public IReadOnlyList<(string Id, string Title, string Chart)> Charts { get; private set; } = [];

    public async Task<IActionResult> OnGetAsync()
    {
        var last = await Latest(db).FirstOrDefaultAsync();
        if (last is null)
        {
            return Redirect("/profile");
        }

        Last = last;
        var today = await clock.Today();
        var since = today.AddDays(1 - CompositionChart.Days);
        Recent = await Latest(db).Where(w => w.MeasuredOn >= since).ToListAsync();
        if (Recent.Count < 2)
        {
            return Page();
        }

        static IReadOnlyList<MassPoint> Series(IEnumerable<BodyWeight> weighIns, Func<BodyWeight, decimal?> mass) =>
            [.. weighIns.Reverse().Where(w => mass(w) is not null).Select(w => new MassPoint(w.MeasuredOn.ToDateTime(w.MeasuredAt ?? TimeOnly.MinValue), mass(w)!.Value))];
        var masses = new[] { ("fat", "Composition.Fat", Series(Recent, w => w.FatMassKg)), ("muscle", "Composition.Muscle", Series(Recent, w => w.MuscleMassKg)) }
            .Where(m => m.Item3.Count >= 2).ToList();
        var scale = CompositionChart.Scale(masses.Select(m => m.Item3));
        Charts = [.. masses.Select(m => (m.Item1, t["Composition.Chart.Title", t[m.Item2].Value].Value, Chart(m.Item3, t[m.Item2].Value, today, scale)))];
        return Page();
    }

    private string Chart(IReadOnlyList<MassPoint> points, string mass, DateOnly today, (int, int) scale)
    {
        string Day(MassPoint p) => p.At.ToString(common["Date.Short"].Value, CultureInfo.CurrentCulture);
        var (first, last) = (points[0], points[^1]);
        var description = t["Composition.Chart.Description", mass, Day(first), Day(last), MeasureField.Kg(first.Kg), MeasureField.Kg(last.Kg)].Value;
        return CompositionChart.Render(points, today, scale, description, t["Weight.KgOn", MeasureField.Kg(last.Kg), Day(last)].Value).ToString()!;
    }
}
