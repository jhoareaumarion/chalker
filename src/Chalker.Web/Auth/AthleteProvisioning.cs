using Chalker.Domain;
using Chalker.Web.Data;
using Microsoft.EntityFrameworkCore;

namespace Chalker.Web.Auth;

/// <summary>
/// Creates the athlete at the first sign-in and refreshes the display name at every later one.
/// <c>Created</c> tells the first sign-in, the one that opens the first arrival (#448). An athlete is found by issuer and subject only; email and username are never used to match.
/// </summary>
internal static class AthleteProvisioning
{
    public static Task<bool> Exists(ChalkerDbContext db, string issuer, string subject) =>
        db.Athletes.AnyAsync(a => a.Issuer == issuer && a.Subject == subject);

    public static async Task<(Athlete Athlete, bool Created)> SignIn(ChalkerDbContext db, string issuer, string subject, string displayName, DateTimeOffset now)
    {
        var athlete = await db.Athletes.SingleOrDefaultAsync(a => a.Issuer == issuer && a.Subject == subject);
        var created = athlete is null;
        if (athlete is null)
        {
            athlete = Athlete.FirstSignIn(issuer, subject, displayName, now);
            db.Athletes.Add(athlete);
        }
        else
        {
            athlete.SignedInAgain(displayName, now);
        }

        await db.SaveChangesAsync();
        return (athlete, created);
    }
}
