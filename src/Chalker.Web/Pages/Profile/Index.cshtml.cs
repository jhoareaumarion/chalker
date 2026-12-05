using Chalker.Web.Auth;
using Chalker.Web.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace Chalker.Web.Pages.Profile;

internal sealed class IndexModel(ChalkerDbContext db, Clock clock) : PageModel
{
    public string DisplayName { get; private set; } = "";

    public DateTimeOffset JoinedAt { get; private set; }

    public async Task<IActionResult> OnGetAsync()
    {
        var id = User.AthleteId();
        var athlete = id is null ? null : await db.Athletes.AsNoTracking().SingleOrDefaultAsync(a => a.Id == id);
        if (athlete is null)
        {
            return NotFound();
        }

        DisplayName = athlete.DisplayName;
        JoinedAt = clock.ToLocal(athlete.JoinedAt);
        return Page();
    }
}
