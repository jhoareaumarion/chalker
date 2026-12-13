using Chalker.Domain;
using System.Text.Encodings.Web;
using Chalker.Web.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Extensions.Localization;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Chalker.Web.Pages.Skills;

/// <summary>
/// One skill: my state, what comes before it and what it leads to as a small tree (#29), and the level I reached on it
/// (#37, #15), set with a slider. A locked skill takes a second post, from the confirmation this page renders.
/// </summary>
internal sealed class SkillModel(
    ChalkerDbContext db, SkillCatalogue catalogue, Clock clock, TimeProvider time,
    IStringLocalizer<Resources.Skills> text) : PageModel
{
    /// <summary>The position of the slider: 0 for "not yet", else the level of that rank.</summary>
    [BindProperty]
    public int? Position { get; set; }

    [BindProperty]
    public DateOnly? Date { get; set; }

    [BindProperty]
    public string? Note { get; set; }

    [BindProperty]
    public bool Confirmed { get; set; }

    /// <summary>The position the page showed when the athlete chose, so that a change made since is seen (#197).</summary>
    [BindProperty]
    public int? Had { get; set; }

    public Skill Skill { get; private set; } = null!;

    public SkillState State { get; private set; }

    public SkillAchievement? Achievement { get; private set; }

    public IReadOnlyList<SkillRow> Requires { get; private set; } = [];

    public IReadOnlyList<SkillRow> LeadsTo { get; private set; } = [];

    /// <summary>My level, or null.</summary>
    public int? Level { get; private set; }

    /// <summary>The prerequisites I have not achieved.</summary>
    public IReadOnlyList<SkillRow> Missing { get; private set; } = [];

    /// <summary>After marking: what became available.</summary>
    public IReadOnlyList<Skill> Unlocked { get; private set; } = [];

    public bool JustMarked { get; private set; }

    /// <summary>How many lines <c>Cheer.1</c>, <c>Cheer.2</c>... the resources hold.</summary>
    public const int Cheers = 12;

    /// <summary>The line under the announcement, drawn each time so that it does not always read the same.</summary>
    public int Cheer { get; } = Random.Shared.Next(1, Cheers + 1);

    public bool Confirming { get; private set; }

    public IReadOnlyList<SkillAchievementError> Errors { get; private set; } = [];

    public DateOnly Today { get; private set; }

    public AchievementForm Form => new(Date, Note, Today, Errors);

    public async Task<IActionResult> OnGetAsync(string key, bool marked)
    {
        if (!await Load(key))
        {
            return NotFound();
        }

        Position = SavedPosition;
        Date = Today;
        JustMarked = marked && Achievement is not null;
        return Page();
    }

    public async Task<IActionResult> OnPostAsync(string key)
    {
        if (!await Load(key))
        {
            return NotFound();
        }

        // The slider only sends one of its positions.
        if (Position is not { } position || position < 0 || position > Skill.Levels.Count)
        {
            return BadRequest();
        }

        // What the phone kept was chosen from a level that has changed since, from another device: it is not
        // overwritten, and the athlete is told (ADR 0025).
        if (Request.Headers.ContainsKey(AppliedOnce.Header) && Had is { } had && had != SavedPosition)
        {
            var said = Level is { } now ? text["Conflict.Marked", text.Set(Skill, now)].Value : text["Conflict.Removed"].Value;
            return new ContentResult
            {
                StatusCode = StatusCodes.Status409Conflict,
                ContentType = "text/html; charset=utf-8",
                Content = $"<p class=\"error-msg\">{HtmlEncoder.Default.Encode(said)}</p>",
            };
        }

        // "Not yet" clears a saved level, after confirmation.
        if (position == 0)
        {
            return Redirect(Achievement is null ? $"/skills/{key}" : $"/skills/{key}/remove");
        }

        var (input, errors) = SkillAchievementInput.Validate(Date, Note, Today);
        if (input is null)
        {
            Errors = errors;
            return Page();
        }

        var level = Skill.Levels[position - 1];
        // The saved level sent again with nothing else, such as a double tap: its date and note are kept.
        if (level == Level && input.Note is null && input.AchievedOn == Today)
        {
            return Redirect($"/skills/{key}");
        }

        if (State == SkillState.Locked && !Confirmed)
        {
            Note = input.Note;
            Confirming = true;
            return Page();
        }

        var raised = Level is null || level > Level;
        if (Achievement is null)
        {
            db.SkillAchievements.Add(SkillAchievement.Create(key, level, input, time.GetUtcNow()));
        }
        else
        {
            Achievement.Reach(level, input, time.GetUtcNow());
        }

        try
        {
            await db.SaveChangesAsync();
        }
        catch (DbUpdateException e) when (e.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            return Redirect($"/skills/{key}");
        }

        return Redirect(raised ? $"/skills/{key}?marked=true" : $"/skills/{key}");
    }

    public int SavedPosition => Level is { } level ? Skill.Levels.Count(l => l <= level) : 0;

    private async Task<bool> Load(string key)
    {
        if (catalogue.Find(key) is not { } skill)
        {
            return false;
        }

        var progress = await db.SkillProgress(catalogue);
        Today = await clock.Today();
        Skill = skill;
        State = progress.StateOf(skill);
        Level = progress.LevelOf(skill);
        Achievement = await db.SkillAchievements.SingleOrDefaultAsync(a => a.SkillKey == key);
        Requires = [.. skill.Requires.Select(k => Row(catalogue.Get(k)))];
        Missing = [.. Requires.Where(r => r.State != SkillState.Achieved)];
        LeadsTo = [.. catalogue.LeadsTo(key).Select(Row)];
        Unlocked = [.. catalogue.LeadsTo(key).Where(s => progress.StateOf(s) == SkillState.Available)];
        return true;

        SkillRow Row(Skill other) => new(other, progress.StateOf(other), Detail: null, ShowState: true, progress.LevelOf(other));
    }
}
