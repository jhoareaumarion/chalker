using System.Globalization;
using Chalker.Domain;
using Chalker.Web.Data;
using Chalker.Web.Security;
using Microsoft.EntityFrameworkCore;

namespace Chalker.Web.Operations;

/// <summary>
/// <c>switch delete</c> (#1141): deletes for good what the site has of an athlete whose logbook is in the app. Their row
/// stays, and so do the backups of their phone. Everything is one transaction that holds their row from the start, as a save,
/// a switch, an undo and the backups do: each of them comes before, or finds the logbook deleted.
/// </summary>
internal sealed class LogbookDeletion(ChalkerSettings settings, TimeProvider time, OpenWearables wearables, BackupStore backups, TextWriter output, TextWriter error)
{
    /// <summary>What the operator adds to delete. Without it the command says what it would do.</summary>
    public const string Word = "for-good";

    /// <summary>
    /// Their user in Open Wearables goes last before the commit. If it cannot, the site is as before. If the commit then fails,
    /// the site still has everything, the identifier of that user included: the same command asked again finds it gone, and
    /// finishes. After the commit instead, a failure would leave health data there while the site says that all is deleted.
    /// </summary>
    public async Task<int> Run(DbContextOptions<ChalkerDbContext> options, Guid id, bool forGood)
    {
        await using var db = new ChalkerDbContext(options, CurrentAthlete.For(id));
        await using var transaction = await db.Database.BeginTransactionAsync();
        if (await db.Athletes.Where(a => a.Id == id).ExecuteUpdateAsync(set => set.SetProperty(a => a.TimeZone, a => a.TimeZone)) == 0)
        {
            error.WriteLine("No such athlete.");
            return 1;
        }

        var athlete = await db.Athletes.SingleAsync(a => a.Id == id);
        var today = new SiteRules(settings, time).TodayOf(athlete);
        if (WhyNot(athlete, today) is { } why)
        {
            return Refuse(why);
        }

        Backup? backup;
        try
        {
            backup = await backups.WholeSinceOfHeld(id, athlete.SwitchedAt!.Value, athlete.SwitchBackupId, CancellationToken.None);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return Refuse($"their backups cannot be read ({e.GetType().Name})");
        }

        if (backup is null)
        {
            return Refuse("no whole backup received since their switch is on the volume");
        }

        foreach (var (table, rows) in await AthleteRows.Count(db, id, CancellationToken.None))
        {
            output.WriteLine(string.Create(CultureInfo.InvariantCulture, $"{table}: {rows}{(table == AthleteRows.Unlinked ? " (they stay in the catalogue, without their author)" : "")}"));
        }

        output.WriteLine(athlete.WearablesUserId is null ? "Open Wearables: no user" : "Open Wearables: their user, with its data");
        output.WriteLine(string.Create(CultureInfo.InvariantCulture, $"Relies on the backup received on {backup.ReceivedAt.UtcDateTime:yyyy-MM-dd HH:mm} UTC, {backup.Size} bytes, read to the end."));
        if (!forGood)
        {
            output.WriteLine($"Nothing changed. To delete all this: switch delete {id} {Word}");
            return 0;
        }

        var user = athlete.WearablesUserId;
        await AthleteRows.Delete(db, id, CancellationToken.None);
        athlete.DeleteFromSite(today, time.GetUtcNow());
        await db.SaveChangesAsync();
        // A sign-in does not wait for this transaction: one may come at any moment, now or after.
        var left = (await AthleteRows.Count(db, id, CancellationToken.None)).Where(t => t.Rows > 0 && t.Table != "auth_sessions").Select(t => t.Table).ToList();
        if (left.Count > 0)
        {
            return Refuse($"rows would be left in {string.Join(", ", left)}");
        }

        if (user is { } gone && !await wearables.DeleteUser(gone, CancellationToken.None))
        {
            return Refuse("Open Wearables did not delete their user. Try again later");
        }

        try
        {
            await transaction.CommitAsync();
        }
        catch (Exception e) when (e is Npgsql.NpgsqlException or InvalidOperationException or IOException)
        {
            error.WriteLine($"The end is not confirmed: {e.Message}");
            error.WriteLine(user is null ? "Open Wearables had no user of theirs." : "Their user in Open Wearables is deleted.");
            error.WriteLine("Look at switch list: unless it says « deleted on », run the same command again, and do not undo the switch.");
            return 1;
        }

        output.WriteLine("Deleted. Their row and the backups of their phone stay.");
        return 0;
    }

    private string? WhyNot(Athlete athlete, DateOnly today) => athlete.Logbook switch
    {
        LogbookPlace.Site => "they have not switched",
        LogbookPlace.Never => "the site never had a logbook of theirs",
        LogbookPlace.Deleted => "the site has deleted their logbook already",
        _ when !athlete.MayDelete(today) => string.Create(CultureInfo.InvariantCulture, $"their logbook may be deleted from {athlete.DeletionFrom:yyyy-MM-dd} on, not before"),
        _ when settings.Backups is null => "the backups are not configured here, so none can be checked",
        _ when athlete.WearablesUserId is not null && settings.Wearables is null => "they have a user in Open Wearables, which is not configured here: its data would stay",
        _ => null,
    };

    private int Refuse(string why)
    {
        error.WriteLine($"Nothing changed: {why}.");
        return 1;
    }
}
