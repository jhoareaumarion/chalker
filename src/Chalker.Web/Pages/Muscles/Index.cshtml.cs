using Chalker.Domain;
using Chalker.Web.Data;
using Chalker.Web.Operations;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Chalker.Web.Pages.Muscles;

/// <summary>
/// The muscle review (#386, ADR 0039): what the home tile opens. My estimated muscle fatigue from the last days (#374)
/// and my volume of each muscle over the last 21 days (#387), side by side so that the priority of the tile can be
/// understood (#388).
/// </summary>
internal sealed class MusclesModel(Clock clock, ChalkerDbContext db, MovementCatalogue movements, ChalkerSettings settings) : PageModel
{
    public MuscleReview Review { get; private set; } = null!;

    /// <summary>Null when no muscle is estimated fatigued.</summary>
    public MuscleLevels? Fatigue { get; private set; }

    /// <summary>The muscles by weekly volume; the ones it leaves out are in <see cref="Untouched"/>.</summary>
    public MuscleLevels Volume { get; private set; } = new([], [], []);

    public IReadOnlyList<string> Untouched { get; private set; } = [];

    public async Task OnGetAsync()
    {
        Review = await MuscleReview.Load(db, movements, settings, DateOnly.FromDateTime((await clock.Now()).DateTime));
        Fatigue = SessionMuscles.Levels(Review.Fatigue, MuscleFatigue.Thresholds);
        Volume = MuscleVolume.Levels(Review.Volume) ?? Volume;
        Untouched = [.. MovementCatalogue.Muscles.Except(Volume.Principal).Except(Volume.Secondary).Except(Volume.Support)];
    }
}
