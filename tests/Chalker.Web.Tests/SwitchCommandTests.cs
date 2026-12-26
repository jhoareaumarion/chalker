using System.Globalization;
using Chalker.Web.Data;
using Chalker.Web.Operations;
using Chalker.Web.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Chalker.Web.Tests;

// #1139: what the operator decides about the switch of an athlete, in the pod.
public class SwitchCommandTests(PostgresServer postgres) : IAsyncLifetime
{
    private const string Switched = "switched_at = '2027-01-12T18:21:00Z', switch_backup_id = gen_random_uuid(), deletion_from = '2027-02-11'";

    private readonly ChalkerFactory _app = new(postgres);
    private string _id = "";

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        await _app.InitializeAsync();
        _app.Time.SetUtcNow(new DateTimeOffset(2027, 1, 14, 9, 0, 0, TimeSpan.Zero));
        await _app.SignedInBrowser(StubUser.Member("a", "Athlete A"));
        await _app.SignedInBrowser(StubUser.Member("b", "Athlete B"));
        _id = (await Db(db => db.Athletes.Where(a => a.Subject == "a").Select(a => a.Id).SingleAsync(Cancel))).ToString();
    }

    public ValueTask DisposeAsync() => _app.DisposeAsync();

    [Fact]
    public async Task The_list_gives_the_names_the_identifiers_and_where_each_logbook_is()
    {
        await Set(Switched + ", app_invited_at = '2027-01-10T09:00:00Z', app_later_count = 2");

        var (code, output, _) = await Run("list");

        Assert.Equal(0, code);
        var lines = output.Trim().Split(Environment.NewLine);
        Assert.Equal(2, lines.Length);
        Assert.Equal($"{_id}  Athlete A: in the app since 2027-01-12, deletion from 2027-02-11; invited on 2027-01-10, « Plus tard » 2 time(s)", lines[0]);
        Assert.EndsWith("  Athlete B: on the site", lines[1], StringComparison.Ordinal);
    }

    [Fact]
    public async Task An_athlete_is_invited_and_again_after_having_answered_later()
    {
        await Set("app_later_count = 3, app_later_at = now()");

        Assert.Equal(0, (await Run("invite", _id)).Code);

        var a = await Athlete("a");
        Assert.Equal((new DateTimeOffset(2027, 1, 14, 9, 0, 0, TimeSpan.Zero), (short)0, (DateTimeOffset?)null), (a.AppInvitedAt, a.AppLaterCount, a.AppLaterAt));
        Assert.Null((await Athlete("b")).AppInvitedAt);
    }

    [Fact]
    public async Task A_date_is_agreed_then_moved_then_taken_back()
    {
        Assert.Equal(0, (await Run("agree", _id, "2027-02-15")).Code);
        Assert.Equal(new DateOnly(2027, 2, 15), (await Athlete("a")).ReadOnlyFrom);
        await Set("read_only_seen_on = '2027-01-16'");
        Assert.Equal(0, (await Run("agree", _id, "2027-03-01")).Code);
        // The message is shown again: the date is another one.
        Assert.Equal((new DateOnly(2027, 3, 1), (DateOnly?)null), ((await Athlete("a")).ReadOnlyFrom, (await Athlete("a")).ReadOnlySeenOn));
        Assert.Equal(0, (await Run("agree", _id, "none")).Code);
        Assert.Null((await Athlete("a")).ReadOnlyFrom);
    }

    [Fact]
    public async Task A_switch_is_undone_and_the_site_takes_changes_again()
    {
        await Set(Switched + ", site_revision = 7");

        Assert.Equal(0, (await Run("undo", _id)).Code);

        var a = await Athlete("a");
        Assert.Equal((null, null, null), ((object?)a.SwitchedAt, (object?)a.SwitchBackupId, (object?)a.DeletionFrom));
        Assert.Equal(new DateTimeOffset(2027, 1, 14, 9, 0, 0, TimeSpan.Zero), a.SwitchUndoneAt);
        Assert.Equal(new DateTimeOffset(2027, 1, 12, 18, 21, 0, TimeSpan.Zero), a.UndoneSwitchedAt);
        // A switch asked late with the copy of before is refused.
        Assert.Equal(8, a.SiteRevision);
    }

    [Theory]
    [InlineData("time_zone = time_zone", "they have not switched")]
    [InlineData("switched_at = now()", "the site never had a logbook of theirs")]
    [InlineData(Switched + ", site_deleted_at = now()", "the site has deleted their logbook")]
    public async Task An_undo_without_a_logbook_to_give_back_is_refused(string state, string why)
    {
        await Set(state);
        var before = await Row();

        var (code, output, error) = await Run("undo", _id);

        Assert.Equal((1, "", $"Nothing changed: {why}."), (code, output, error.Trim()));
        Assert.Equal(before, await Row());
    }

    [Theory]
    [InlineData("invite")]
    [InlineData("agree")]
    public async Task An_athlete_who_switched_is_neither_invited_nor_given_a_date(string verb)
    {
        await Set(Switched);
        var before = await Row();

        Assert.Equal(1, (await (verb == "agree" ? Run(verb, _id, "2027-02-15") : Run(verb, _id))).Code);

        Assert.Equal(before, await Row());
    }

    [Fact]
    public async Task What_is_not_understood_changes_nothing()
    {
        var before = await Row();

        Assert.Equal(1, (await Run("agree", _id, "2027-01-02")).Code);
        Assert.Equal(1, (await Run("undo", Guid.NewGuid().ToString())).Code);
        foreach (var args in new string[][] { [], ["undo"], ["undo", "Athlete A"], ["agree", _id], ["agree", _id, "15/02/2027"], ["delete"], ["delete", _id, "yes"], ["delete", _id, "for-good", "now"], ["list", _id] })
        {
            var (code, _, error) = await Run(args);
            Assert.Equal(2, code);
            Assert.Contains("switch agree <athlete id> <yyyy-mm-dd | none>", error, StringComparison.Ordinal);
        }

        Assert.Equal(before, await Row());
    }

    private async Task<(int Code, string Output, string Error)> Run(params string[] args)
    {
        using var output = new StringWriter(CultureInfo.InvariantCulture);
        using var error = new StringWriter(CultureInfo.InvariantCulture);
        var code = await SwitchCommand.Run(args, _app.Services.GetRequiredService<IConfiguration>(), _app.Time, output, error);
        return (code, output.ToString(), error.ToString());
    }

    private Task<Domain.Athlete> Athlete(string subject) => Db(db => db.Athletes.AsNoTracking().SingleAsync(a => a.Subject == subject, Cancel));

    private Task<string> Row() => Db(db => db.Database.SqlQueryRaw<string>("select a::text as \"Value\" from athletes a where subject = 'a'").SingleAsync(Cancel));

    private Task<int> Set(string columns) => Db(db => db.Database.ExecuteSqlRawAsync(string.Create(CultureInfo.InvariantCulture, $"update athletes set {columns} where subject = 'a'"), Cancel));

    private async Task<T> Db<T>(Func<ChalkerDbContext, Task<T>> work)
    {
        await using var scope = _app.Services.CreateAsyncScope();
        return await work(scope.ServiceProvider.GetRequiredService<ChalkerDbContext>());
    }
}
