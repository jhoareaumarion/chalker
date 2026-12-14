using Chalker.Domain;
using Chalker.Web.Auth;
using Chalker.Web.Data;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace Chalker.Web.Pages.Profile;

/// <summary>What the pages of the settings menu share: the athlete signed in.</summary>
internal abstract class SettingsPageModel(ChalkerDbContext db) : PageModel
{
    protected ChalkerDbContext Db => db;

    protected async Task<Athlete?> Load(bool tracked)
    {
        var id = User.AthleteId();
        var athletes = tracked ? db.Athletes : db.Athletes.AsNoTracking();
        return id is null ? null : await athletes.SingleOrDefaultAsync(a => a.Id == id);
    }
}
