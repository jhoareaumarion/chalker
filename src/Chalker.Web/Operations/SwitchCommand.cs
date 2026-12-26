using System.Globalization;
using Chalker.Domain;
using Chalker.Web.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace Chalker.Web.Operations;

/// <summary>
/// <c>switch list | invite | agree | undo | delete</c> (#1139, #1141): what the operator decides about the passage of an athlete from the site
/// to the app. It reads and writes the row of the athlete, and nothing of their training, but for <c>delete</c>
/// (<see cref="LogbookDeletion"/>), which is never run otherwise. See
/// docs/how-to/switch-an-athlete-to-the-app.md.
/// </summary>
internal static class SwitchCommand
{
    private const string Usage = """
        Usage:
          switch list
          switch invite <athlete id>
          switch agree <athlete id> <yyyy-mm-dd | none>
          switch undo <athlete id>
          switch delete <athlete id> [for-good]
        """;

    public static async Task<int> Run(string[] args, IConfiguration config, TimeProvider time, TextWriter output, TextWriter error, ILoggerFactory? loggers = null, HttpMessageHandler? wearables = null)
    {
        Func<Athlete, string?> change;
        string done;
        var now = time.GetUtcNow();
        switch (args)
        {
            case ["list"]:
                change = _ => null;
                done = "";
                break;
            case ["invite", _]:
                change = a => a.SwitchedAt is not null ? "their logbook is in the app already" : Do(() => a.InviteToTheApp(now));
                done = "Invited: the site speaks of the app to them, on Android.";
                break;
            case ["agree", _, "none"]:
                change = a => Do(() => a.AgreeOnReadOnlyFrom(null));
                done = "No date any more: the site takes their changes.";
                break;
            case ["agree", _, var text] when DateOnly.TryParseExact(text, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day):
                change = a => a.SwitchedAt is not null ? "their logbook is in the app already"
                    : day < DateOnly.FromDateTime(now.UtcDateTime) ? "this day is past"
                    : Do(() => a.AgreeOnReadOnlyFrom(day));
                done = string.Create(CultureInfo.InvariantCulture, $"The site is read only for them from {day:yyyy-MM-dd}. Nothing is deleted.");
                break;
            case ["undo", _]:
                change = a => a.UndoSwitch(now) ? null : a.Logbook switch
                {
                    LogbookPlace.Site => "they have not switched",
                    LogbookPlace.Never => "the site never had a logbook of theirs",
                    _ => "the site has deleted their logbook",
                };
                done = "Undone: the site takes their changes again. What they noted in the app since the switch is not on it.";
                break;
            case ["delete", _] or ["delete", _, LogbookDeletion.Word]:
                change = _ => null;
                done = "";
                break;
            default:
                error.WriteLine(Usage);
                return 2;
        }

        var id = Guid.Empty;
        if (args.Length > 1 && !Guid.TryParse(args[1], out id))
        {
            error.WriteLine(Usage);
            return 2;
        }

        try
        {
            var options = new DbContextOptionsBuilder<ChalkerDbContext>().UseNpgsql(DatabaseSettings.Load(config).ConnectionString).Options;
            if (args[0] == "delete")
            {
                return await Delete(config, time, options, id, args.Length == 3, output, error, loggers ?? NullLoggerFactory.Instance, wearables);
            }

            await using var db = new ChalkerDbContext(options);
            if (args.Length == 1)
            {
                await List(db, output);
                return 0;
            }

            await using var transaction = await db.Database.BeginTransactionAsync();
            // Their row is held first, as a save and a switch hold it: this waits for them, and they for this.
            if (await db.Athletes.Where(a => a.Id == id).ExecuteUpdateAsync(set => set.SetProperty(a => a.TimeZone, a => a.TimeZone)) == 0)
            {
                error.WriteLine("No such athlete.");
                return 1;
            }

            var athlete = await db.Athletes.SingleAsync(a => a.Id == id);
            if (change(athlete) is { } why)
            {
                error.WriteLine($"Nothing changed: {why}.");
                return 1;
            }

            await db.SaveChangesAsync();
            await transaction.CommitAsync();
            output.WriteLine(done);
            return 0;
        }
        catch (Exception e) when (e is SettingsException or Npgsql.NpgsqlException or InvalidOperationException or DbUpdateException)
        {
            error.WriteLine($"Nothing changed: {e.Message}");
            return 1;
        }
    }

    /// <summary>The only verb that needs more than the database: the volume of the backups, and Open Wearables.</summary>
    private static async Task<int> Delete(
        IConfiguration config, TimeProvider time, DbContextOptions<ChalkerDbContext> options, Guid id, bool forGood, TextWriter output, TextWriter error, ILoggerFactory loggers, HttpMessageHandler? handler)
    {
        var settings = ChalkerSettings.Load(config);
        // As the application calls it: no redirect followed, and its own limits of time.
        using var http = handler is null
            ? new HttpClient(new SocketsHttpHandler { AllowAutoRedirect = false }) { Timeout = Timeout.InfiniteTimeSpan }
            : new HttpClient(handler, disposeHandler: false) { Timeout = Timeout.InfiniteTimeSpan };
        var deletion = new LogbookDeletion(
            settings,
            time,
            new OpenWearables(http, settings, loggers.CreateLogger<OpenWearables>()),
            new BackupStore(settings, time, loggers.CreateLogger<BackupStore>()),
            output,
            error);
        return await deletion.Run(options, id, forGood);
    }

    private static string? Do(Action act)
    {
        act();
        return null;
    }

    private static async Task List(ChalkerDbContext db, TextWriter output)
    {
        foreach (var a in await db.Athletes.AsNoTracking().OrderBy(a => a.DisplayName).ThenBy(a => a.Id).ToListAsync())
        {
            var facts = new List<string>
            {
                a.Logbook switch
                {
                    LogbookPlace.Site => "on the site",
                    LogbookPlace.App => $"in the app since {Day(a.SwitchedAt)}, deletion from {Day(a.DeletionFrom)}",
                    LogbookPlace.Deleted => $"in the app since {Day(a.SwitchedAt)}, deleted on {Day(a.SiteDeletedAt)}",
                    _ => "in the app from the first day",
                },
            };
            if (a.AppInvitedAt is not null)
            {
                facts.Add(string.Create(CultureInfo.InvariantCulture, $"invited on {Day(a.AppInvitedAt)}, « Plus tard » {a.AppLaterCount} time(s)"));
            }

            if (a.ReadOnlyFrom is not null)
            {
                facts.Add($"read only from {Day(a.ReadOnlyFrom)}");
            }

            if (a.SwitchUndoneAt is not null)
            {
                facts.Add($"a switch undone on {Day(a.SwitchUndoneAt)}");
            }

            output.WriteLine($"{a.Id}  {a.DisplayName}: {string.Join("; ", facts)}");
        }
    }

    private static string Day(DateTimeOffset? at) => at?.UtcDateTime.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? "";

    private static string Day(DateOnly? day) => day?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? "";
}
