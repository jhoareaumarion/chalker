using Chalker.Domain;
using Chalker.Web.Auth;
using Chalker.Web.Data;
using Chalker.Web.Operations;
using Chalker.Web.Security;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace Chalker.Web.Pages.Profile;

/// <summary>What the reset deletes, counted for the athlete signed in (#554); the workouts (#898) and nights (#907) received from a watch.</summary>
internal sealed record ResetCounts(int Sessions, int Records, int Skills, int Workouts = 0, int Nights = 0)
{
    public static async Task<ResetCounts> Of(ChalkerDbContext db, SkillCatalogue skills) =>
        new(await db.Sessions.CountAsync(), await db.RepMaxRecords.CountAsync(), (await db.SkillProgress(skills)).Achieved.Count, await db.Workouts.CountAsync(), await db.Nights.CountAsync());
}

/// <summary>The question of the reset, as the dialog of the profile or as this page: the counts, and the word refused.</summary>
/// <param name="Wearables">The athlete has a user in Open Wearables (#832, #862): the list names the connected apps.</param>
/// <param name="WearablesFailed">Open Wearables did not delete it, so nothing was reset (ADR 0058).</param>
internal sealed record ResetQuestion(ResetCounts Counts, bool Refused, bool Wearables = false, bool WearablesFailed = false);

/// <summary>
/// Resets the athlete's account (#554): deletes the athlete and everything they own, then signs them out of Chalker and
/// Keycloak, so that the next sign-in creates the athlete again and opens the first arrival. The dialog of the profile
/// posts here; without the script this page asks the same question. The athlete is the one of the session, never one
/// named by the request, and the server checks the typed word.
/// </summary>
[Changes(SiteChange.OwnData)]
internal sealed class ResetModel(ChalkerDbContext db, SkillCatalogue skills, ChalkerSettings settings, OpenWearables wearables, BackupStore backups, ILogger<ResetModel> logger) : PageModel
{
    /// <summary>The word to type, any case, surrounding spaces ignored.</summary>
    public const string ConfirmationWord = "EFFACER";

    /// <summary>Where Keycloak's sign-out returns: a public page that says the reset is done.</summary>
    public const string DonePath = "/profile/reset/done";

    [BindProperty]
    public string? Word { get; set; }

    public ResetQuestion Question { get; private set; } = null!;

    public static bool Confirms(string? word) => string.Equals(word?.Trim(), ConfirmationWord, StringComparison.OrdinalIgnoreCase);

    public async Task<IActionResult> OnGetAsync()
    {
        Question = new(await ResetCounts.Of(db, skills), Refused: false, Wearables: await WearablesUser() is not null);
        return Page();
    }

    /// <summary>The athlete's user in Open Wearables, when it is configured: the reset deletes it first, Withings and Polar with it (ADR 0058).</summary>
    private async Task<Guid?> WearablesUser() =>
        settings.Wearables is null || User.AthleteId() is not { } id ? null
        : await db.Athletes.Where(a => a.Id == id).Select(a => a.WearablesUserId).SingleOrDefaultAsync();

    public async Task<IActionResult> OnPostAsync()
    {
        if (User.AthleteId() is not { } athleteId)
        {
            return NotFound();
        }

        var wearablesUser = await WearablesUser();
        if (!Confirms(Word))
        {
            Question = new(await ResetCounts.Of(db, skills), Refused: true, Wearables: wearablesUser is not null);
            return Page();
        }

        // The backups of the app (#1092): if they could not go, nothing is reset. They go once the rest is committed.
        try
        {
            await backups.MarkForReset(db, athleteId, HttpContext.RequestAborted);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            logger.LogError("Account not reset, its backups cannot be reached ({Reason})", e.GetType().Name);
            return StatusCode(StatusCodes.Status500InternalServerError);
        }

        await using (var transaction = await db.Database.BeginTransactionAsync())
        {
            // Their row first, as every save does: rows taken in another order could make the two wait for each other (#1139).
            // Held while Open Wearables answers, so that no switch comes in between: it would find its accesses gone.
            await db.Athletes.Where(a => a.Id == athleteId).ExecuteUpdateAsync(set => set.SetProperty(a => a.SiteRevision, a => a.SiteRevision + 1));
            try
            {
                await db.RefuseIfReadOnly(athleteId, HttpContext.RequestAborted);
            }
            catch (SiteIsReadOnlyException)
            {
                backups.UnmarkForReset(athleteId);
                throw;
            }

            // The user in Open Wearables goes first, with its health data: if it stays, nothing is reset (ADR 0058).
            if (wearablesUser is { } user && !await wearables.DeleteUser(user, HttpContext.RequestAborted))
            {
                await transaction.RollbackAsync();
                backups.UnmarkForReset(athleteId);
                Question = new(await ResetCounts.Of(db, skills), Refused: false, Wearables: true, WearablesFailed: true);
                return Page();
            }

            // The ownership filter already limits each delete to the athlete; the condition says it again.
            // A session takes its parts, sets, lines, quantities, planned sets and the records it confirmed.
            await db.RepMaxRecords.Where(r => r.AthleteId == athleteId).ExecuteDeleteAsync();
            await db.PrAttemptDismissals.Where(d => d.AthleteId == athleteId).ExecuteDeleteAsync();
            // Before the sessions they are linked to, which would only unlink them.
            await db.Workouts.Where(w => w.AthleteId == athleteId).ExecuteDeleteAsync();
            await db.Nights.Where(n => n.AthleteId == athleteId).ExecuteDeleteAsync();
            await db.Sessions.Where(s => s.AthleteId == athleteId).ExecuteDeleteAsync();
            await db.SkillAchievements.Where(a => a.AthleteId == athleteId).ExecuteDeleteAsync();
            await db.BodyWeights.Where(w => w.AthleteId == athleteId).ExecuteDeleteAsync();
            await db.WearableRecords.Where(r => r.AthleteId == athleteId).ExecuteDeleteAsync();
            await db.PushSubscriptions.Where(s => s.AthleteId == athleteId).ExecuteDeleteAsync();
            await db.AppliedOperations.Where(o => o.AthleteId == athleteId).ExecuteDeleteAsync();
            // The movements they added stay in the shared catalogue, without an author.
            await db.Movements.Where(m => m.CreatedByAthleteId == athleteId)
                .ExecuteUpdateAsync(set => set.SetProperty(m => m.CreatedByAthleteId, (Guid?)null));
            // Their sign-in sessions on every device go with them (cascade).
            await db.Athletes.Where(a => a.Id == athleteId).ExecuteDeleteAsync();
            await transaction.CommitAsync();
        }

        backups.DeleteAll(athleteId);

        logger.LogInformation("Athlete {AthleteId} reset their account", athleteId);

        // As at sign-out (#192): the browser erases the copies of pages, the outbox and the service worker.
        Response.Headers["Clear-Site-Data"] = "\"storage\"";
        return SignOut(
            new AuthenticationProperties { RedirectUri = DonePath },
            CookieAuthenticationDefaults.AuthenticationScheme,
            OpenIdConnectDefaults.AuthenticationScheme);
    }
}
