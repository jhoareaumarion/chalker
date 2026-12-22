using Chalker.Domain;

namespace Chalker.Web.Pages;

/// <summary>
/// What the three tiles of « Progression » read (#1006, ADR 0064 section 4): for the lifts, the skills and the muscles,
/// where I stand and the next step, from the rules that exist (ADR 0060, 0048 B7, 0007, 0039); nothing is stored.
/// </summary>
internal sealed record Progression(Progression.Strength? Force, Progression.SkillLine Skills, Muscles.MuscleReview Review)
{
    /// <summary>A lift of the tile « Force »: its pictogram only when the seed holds it (ADR 0040).</summary>
    public sealed record Lift(Guid Id, string Name, string? PictogramSlug);

    /// <summary>The line « Force »: a PR to attempt, else a lift to retest, else the latest PR; null with no record.</summary>
    public abstract record Strength(Lift Lift);

    /// <summary>
    /// The PR to attempt with the largest expected gain (ADR 0064), the plan of today or later that holds it, if any, and
    /// what the page « PR à tenter » holds besides: the other PRs to attempt and the lifts to retest.
    /// </summary>
    public sealed record Attempt(Lift Lift, PrToAttempt Pr, (Guid SessionId, DateOnly On)? Planned, int Others, int Retests) : Strength(Lift);

    /// <summary>A lift to retest (0048 B7): its PR and the age of it in months.</summary>
    public sealed record Retest(Lift Lift, int Reps, decimal LoadKg, int Months) : Strength(Lift);

    /// <summary>The latest PR.</summary>
    public sealed record Latest(Lift Lift, int Reps, decimal LoadKg) : Strength(Lift);

    /// <summary>
    /// The line « Skills »: the achieved count out of the total, and the next skill (<see cref="SkillProgress.Next"/>)
    /// with my best set when started; no next skill once every skill is achieved.
    /// </summary>
    public sealed record SkillLine(int Achieved, int Total, Skill? Next, int? Best);
}
