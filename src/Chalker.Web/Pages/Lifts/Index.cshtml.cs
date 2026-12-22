using Chalker.Domain;
using Chalker.Web.Auth;
using Chalker.Web.Data;
using Chalker.Web.Operations;
using Chalker.Web.Pages.Prs;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Chalker.Web.Pages.Lifts;

/// <summary>
/// The lift catalogue (#25): every lift, alphabetically, filtered by part of the name; and adding a missing
/// lift for the whole group (#27). The author is recorded for the operator and never shown.
/// </summary>
internal sealed class IndexModel(ChalkerDbContext db, TimeProvider time, DataRequests dataRequests) : PageModel
{
    public enum AddError
    {
        NameLength,
        Duplicate,
    }

    [BindProperty(SupportsGet = true, Name = "q")]
    public string? Query { get; set; }

    /// <summary>The name typed in the "add a lift" form.</summary>
    [BindProperty]
    public string? NewName { get; set; }

    /// <summary>The filter as applied: trimmed, null when empty.</summary>
    public string? Filter { get; private set; }

    public IReadOnlyList<(Guid Id, string Name)> Lifts { get; private set; } = [];

    public int Total { get; private set; }

    /// <summary>The section has its tab « Progrès » (ADR 0063).</summary>
    public bool ShowsProgress { get; private set; }

    public AddError? Error { get; private set; }

    /// <summary>On a duplicate: the movement that already has the name, and whether it is a lift (only a lift has a page).</summary>
    public (Guid Id, string Name, bool IsLift)? Existing { get; private set; }

    public async Task OnGetAsync()
    {
        Filter = string.IsNullOrWhiteSpace(Query) ? null : Query.Trim();
        if (Filter?.Length > Movement.NameMaxLength)
        {
            Filter = Filter[..Movement.NameMaxLength];
        }

        await List();
    }

    public async Task<IActionResult> OnPostAsync()
    {
        var name = NewName?.Trim() ?? "";
        if (!Movement.IsValidName(name))
        {
            return await Refused(AddError.NameLength);
        }

        if (await FindExisting(name))
        {
            return await Refused(AddError.Duplicate);
        }

        var lift = Movement.AddedBy(User.AthleteId()!.Value, name, isLift: true, time.GetUtcNow());
        db.Movements.Add(lift);
        try
        {
            await db.SaveChangesAsync();
        }
        catch (DbUpdateException e) when (e.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            // Another athlete added the same name in the meantime.
            db.ChangeTracker.Clear();
            await FindExisting(name);
            return await Refused(AddError.Duplicate);
        }

        await dataRequests.Request(lift.Id, lift.Name, isLift: true);
        return Redirect($"/lifts/{lift.Id}?added=true");
    }

    private async Task<bool> FindExisting(string name)
    {
        var key = Movement.KeyOf(name);
        var existing = await db.Movements.AsNoTracking().Where(m => m.NameKey == key).Select(m => new { m.Id, m.Name, m.IsLift }).SingleOrDefaultAsync();
        Existing = existing is null ? null : (existing.Id, existing.Name, existing.IsLift);
        return existing is not null;
    }

    private async Task<IActionResult> Refused(AddError error)
    {
        Error = error;
        await List();
        return Page();
    }

    private async Task List()
    {
        ShowsProgress = await WeightBeside.Shown(db, HttpContext);
        var lifts = db.Movements.AsNoTracking().Where(m => m.IsLift);
        Total = await lifts.CountAsync();

        if (Filter is not null)
        {
            // name_key is case-folded, so a case-insensitive "contains" is a plain one on the folded filter.
            var key = Movement.KeyOf(Filter);
            lifts = lifts.Where(m => m.NameKey.Contains(key));
        }

        var found = await lifts.OrderBy(m => m.NameKey).Select(m => new { m.Id, m.Name }).ToListAsync();
        Lifts = [.. found.Select(l => (l.Id, l.Name))];
    }
}
