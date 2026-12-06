using Chalker.Domain;
using Chalker.Web.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace Chalker.Web.Pages.Lifts;

/// <summary>The lift catalogue (#25): every lift, alphabetically, filtered by part of the name.</summary>
internal sealed class IndexModel(ChalkerDbContext db) : PageModel
{
    [BindProperty(SupportsGet = true, Name = "q")]
    public string? Query { get; set; }

    /// <summary>The filter as applied: trimmed, null when empty.</summary>
    public string? Filter { get; private set; }

    public IReadOnlyList<(Guid Id, string Name)> Lifts { get; private set; } = [];

    public int Total { get; private set; }

    public async Task OnGetAsync()
    {
        Filter = string.IsNullOrWhiteSpace(Query) ? null : Query.Trim();
        if (Filter?.Length > Movement.NameMaxLength)
        {
            Filter = Filter[..Movement.NameMaxLength];
        }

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
