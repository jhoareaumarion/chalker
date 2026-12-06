using Chalker.Domain;
using Chalker.Web.Data;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace Chalker.Web.Pages.Sessions;

/// <summary>
/// My sessions, newest date first, then newest created first (#30). <c>?shown=n</c> shows the first n, a multiple
/// of 20, so "the next 20" adds to the list rather than replacing it. (<c>page</c> is a route value in Razor Pages.)
/// </summary>
internal sealed class IndexModel(ChalkerDbContext db) : PageModel
{
    public const int PageSize = 20;

    public sealed record Row(Guid Id, DateOnly PerformedOn, string? Title, IReadOnlyList<SessionPart> Parts);

    public IReadOnlyList<Row> Rows { get; private set; } = [];

    /// <summary>How many rows this page may show: a multiple of <see cref="PageSize"/>.</summary>
    public int Shown { get; private set; }

    public bool HasMore { get; private set; }

    public async Task OnGetAsync(int shown = PageSize)
    {
        Shown = Math.Clamp(shown / PageSize, 1, 1000) * PageSize;
        var sessions = await db.Sessions.AsNoTracking()
            .OrderByDescending(s => s.PerformedOn).ThenByDescending(s => s.CreatedAt).ThenByDescending(s => s.Id)
            .Take(Shown + 1)
            .Include(s => s.Parts).ThenInclude(p => ((StrengthPart)p).Lift)
            .Include(s => s.Parts).ThenInclude(p => ((StrengthPart)p).Sets)
            .AsSplitQuery()
            .ToListAsync();
        HasMore = sessions.Count > Shown;
        Rows = [.. sessions.Take(Shown).Select(s => new Row(s.Id, s.PerformedOn, s.Title, [.. s.Parts.OrderBy(p => p.Position)]))];
    }
}
