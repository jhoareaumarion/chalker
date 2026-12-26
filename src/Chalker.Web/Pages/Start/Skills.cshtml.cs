using Chalker.Domain;
using Chalker.Web.Data;
using Chalker.Web.Pages.Skills;
using Chalker.Web.Security;
using Microsoft.AspNetCore.Html;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;

namespace Chalker.Web.Pages.Start;

/// <summary>
/// Step 2 of the first arrival (#446, ADR 0044): the skillset trees in declaration mode. A tap on a skill not achieved
/// marks it with every prerequisite it is missing, a tap on an achieved one removes it with every achieved skill that
/// depends on it; each tap is saved at once and the page comes back at the node.
/// </summary>
[Changes]
internal sealed class SkillsModel(ChalkerDbContext db, SkillCatalogue catalogue, IStringLocalizer<Resources.Skills> text, Clock clock, TimeProvider time) : PageModel
{
    /// <summary>What a tap did, carried by the redirect for the status line only.</summary>
    private const string Marked = "marked";

    private const string Removed = "removed";

    public string Skillset { get; private set; } = "";

    public IReadOnlyList<TreeModel.SkillsetLink> Skillsets { get; private set; } = [];

    public IHtmlContent Drawing { get; private set; } = HtmlString.Empty;

    /// <summary>The status line after a tap: its title and, when other skills changed with it, a second line.</summary>
    public (string Title, string? Detail)? Status { get; private set; }

    public async Task<IActionResult> OnGetAsync(string? skillset, string? skill, string? done, int with, int elsewhere)
    {
        var shown = skillset ?? catalogue.Skillsets[0].Key;
        if (catalogue.Skillsets.All(s => s.Key != shown))
        {
            return NotFound();
        }

        var progress = await db.SkillProgress(catalogue);
        Skillset = shown;
        Skillsets = [.. catalogue.Skillsets.Select(s => new TreeModel.SkillsetLink(s.Key, s.Skills.Count(k => progress.Achieved.Contains(k.Key)), s.Skills.Count, s.Skills.Count(k => progress.Started.Contains(k.Key))))];
        Drawing = new SkillTreeMarkup(catalogue, progress, text, declare: true).Skillset(shown);
        if (skill is not null && catalogue.Find(skill) is { } tapped && with >= 0 && elsewhere >= 0 && elsewhere <= with)
        {
            Status = done switch
            {
                Marked => (text["Start.Skills.Marked", tapped.Name].Value, MarkedDetail(with, elsewhere)),
                Removed => (with switch
                {
                    0 => text["Start.Skills.Removed", tapped.Name].Value,
                    1 => text["Start.Skills.RemovedWithOne", tapped.Name].Value,
                    _ => text["Start.Skills.RemovedWith", tapped.Name, with].Value,
                }, null),
                _ => null,
            };
        }

        return Page();
    }

    public async Task<IActionResult> OnPostAsync(string? skillset, string? skill)
    {
        if (skill is null || catalogue.Find(skill) is not { } tapped)
        {
            return NotFound();
        }

        var progress = await db.SkillProgress(catalogue);
        var shown = skillset ?? tapped.Skillset;
        string done;
        IReadOnlyList<Skill> changed;
        if (progress.Achieved.Contains(tapped.Key))
        {
            (done, changed) = (Removed, SkillDeclaration.ToRemove(catalogue, progress, tapped.Key));
            var keys = changed.Select(s => s.Key).ToList();
            db.SkillAchievements.RemoveRange(await db.SkillAchievements.Where(a => keys.Contains(a.SkillKey)).ToListAsync());
        }
        else
        {
            (done, changed) = (Marked, SkillDeclaration.ToMark(catalogue, progress, tapped.Key));
            var keys = changed.Select(s => s.Key).ToList();
            var started = await db.SkillAchievements.Where(a => keys.Contains(a.SkillKey)).ToDictionaryAsync(a => a.SkillKey);
            var (today, now) = (await clock.Today(), time.GetUtcNow());
            foreach (var marked in changed)
            {
                if (started.TryGetValue(marked.Key, out var achievement))
                {
                    achievement.Reach(marked.Full, new SkillAchievementInput.Valid(today, achievement.Note), now);
                }
                else
                {
                    db.SkillAchievements.Add(SkillAchievement.Create(marked.Key, marked.Full, new SkillAchievementInput.Valid(today, null), now));
                }
            }
        }

        await db.SaveChangesAsync();
        var others = changed.Skip(1).ToList();
        var elsewhere = others.Count(s => s.Skillset != tapped.Skillset);
        return Redirect($"{SkillTreeMarkup.DeclarePath}/{shown}?skill={Uri.EscapeDataString(tapped.Key)}&done={done}&with={others.Count}&elsewhere={elsewhere}#n-{Uri.EscapeDataString(tapped.Key)}");
    }

    private string? MarkedDetail(int with, int elsewhere) => (with, elsewhere) switch
    {
        (0, _) => null,
        (1, 0) => text["Start.Skills.MarkedWithOne"].Value,
        (1, _) => text["Start.Skills.MarkedWithOneElsewhere"].Value,
        (_, 0) => text["Start.Skills.MarkedWith", with].Value,
        (_, 1) => text["Start.Skills.MarkedWithOneOfThemElsewhere", with].Value,
        _ => text["Start.Skills.MarkedWithElsewhere", with, elsewhere].Value,
    };
}
