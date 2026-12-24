using System.Globalization;
using Chalker.Domain;
using Chalker.Web.Pages.Sessions;
using static Chalker.Comparison.MadeUp;

namespace Chalker.Comparison.Subjects;

/// <summary>
/// « Enregistrer » on a saved session: what the page of the site does with its forms, in its order, up to the session and
/// the records it removes and adds. Left out: the movements the catalogue lacks, which the page adds in its database.
/// </summary>
internal sealed class SessionCorrections : Subject
{
    /// <summary>The time it is on the phone.</summary>
    private static readonly DateTime Now = new(2026, 12, 14, 19, 0, 0);

    private static readonly DateTimeOffset Instant = new(2026, 12, 14, 18, 0, 0, TimeSpan.Zero);

    private static readonly DateOnly Today = DateOnly.FromDateTime(Now);

    private static readonly MovementChoices Choices = new(AllMovements, Movements);

    private static readonly HashSet<Guid> Lifts = [.. AllMovements.Where(m => m.IsLift).Select(m => m.Id)];

    protected override IEnumerable<Case> Cases()
    {
        foreach (var (name, _) in Sessions().Concat(SessionForms.MoreSessions()))
        {
            var at = Saved(name);
            var performed = at.PerformedOn.ToDateTime(at.PerformedAt);
            yield return Of($"Saved as it was: {name}", at, performed, at.Rpe);
            yield return Of($"Moved to an hour ago: {name}", Saved(name), Now.AddHours(-1), 7);
            yield return Of($"Moved to tomorrow: {name}", Saved(name), Now.AddDays(1), 7);
        }

        var earlier = Now.AddDays(-3);
        Session Force(params string[] loads) => Session(earlier, MadeUp.Force("Back squat", [.. loads.Select(l => ("3", l))]));
        RepMaxRecord[] Own(Session session, params decimal[] loads) =>
        [
            Squat(3, 90, new(2026, 11, 1)),
            .. loads.Select(l => Squat(3, l, session.PerformedOn, session.Id)),
        ];
        Session Done() => Force("100", "105");
        foreach (var (name, loads, record) in new (string, string[], decimal)[]
        {
            ("The same loads", ["100", "105"], 105),
            ("A heavier set", ["100", "110"], 105),
            ("A lighter set, still a PR", ["100", "95"], 105),
            ("No set beats the PR any more", ["80", "85"], 105),
            ("A record corrected by hand above every set", ["100", "105"], 107.5m),
            ("A record corrected by hand below the heaviest set", ["100", "105"], 102.5m),
            ("A record corrected by hand to a load of no set, the sets then lighter", ["100", "101"], 102.5m),
        })
        {
            var session = Done();
            yield return Of($"PR: {name}", session, earlier, null, () => [Loads(loads)], Own(session, record));
        }

        var removed = Done();
        yield return Of("PR: the part removed, another in its place", removed, earlier, null, () => [Words()], Own(removed, 105));

        var dated = Done();
        yield return Of("PR: moved before a heavier record", dated, earlier.AddDays(-10), null, () => [Loads(["100", "105"])], [.. Own(dated, 105), Squat(3, 120, DateOnly.FromDateTime(earlier.AddDays(-5)))]);
        var later = Done();
        yield return Of("PR: moved after a heavier record", later, Now.AddHours(-1), null, () => [Loads(["100", "105"])], [.. Own(later, 105), Squat(3, 120, DateOnly.FromDateTime(Now.AddDays(-1)))]);

        yield return Of("Rated", Done(), earlier, 9, () => [Loads(["100", "105"])]);
        yield return Of("The rating taken away", Done(), earlier, null, () => [Loads(["100", "105"])]);
        yield return Of("Its notes", Done(), earlier, null, () => [Loads(["100", "105"])], notes: "  Bien\n");

        foreach (var minutes in new[] { "52", " 52 ", "1", "240", "241", "0", "abc", "-5", "" })
        {
            yield return Of($"Duration typed {minutes}|", Done(), earlier, null, () => [Loads(["100", "105"])], minutes: minutes);
        }

        Session Typed()
        {
            var session = Done();
            session.TypeDuration(3000, Created);
            return session;
        }

        yield return Of("Duration already typed, typed again", Typed(), earlier, null, () => [Loads(["100", "105"])], minutes: "50");
        yield return Of("Duration already typed, left alone", Typed(), earlier, null, () => [Loads(["100", "105"])]);

        // Plans: one of a past day is done by saving it, one to come stays a plan.
        var due = () => Plan(Now.AddDays(-1), MadeUp.Force("Back squat", ("3", "100")), Amrap("10", null, null, Line("Burpee", "10")));

        yield return Of("Validated", due(), Now.AddDays(-1), 8, () => [Loads(["100"]), Scored()], [Squat(3, 90, new(2026, 11, 1))]);
        yield return Of("Validated, without its score", due(), Now.AddDays(-1), 8, () => [Loads(["100"]), Unscored()], [Squat(3, 90, new(2026, 11, 1))]);
        yield return Of("Due, moved to later", due(), Now.AddDays(2), 8, () => [Loads(["100"]), Unscored()], minutes: "50");
        yield return Of("Due, moved to later with its score", due(), Now.AddDays(2), 8, () => [Loads(["100"]), Scored()]);
        yield return Of("A plan of today, not yet its hour, saved as it was", Plan(Now.AddHours(2), MadeUp.Force("Back squat", ("3", "100"))), Now.AddHours(2), null, () => [Loads(["100"])]);
        Session Next() => Plan(Now.AddDays(3), MadeUp.Force("Back squat", ("3", "100")));
        yield return Of("A plan to come, another load", Next(), Now.AddDays(3), 5, () => [Loads(["130"])], [Squat(3, 90, new(2026, 11, 1))]);
        yield return Of("A plan to come, moved to the past", Next(), Now.AddDays(-1), null, () => [Loads(["100"])]);
        yield return Of("A plan to come, given a score", Next(), Now.AddDays(3), null, () => [Scored()]);
        yield return Of("A done session, moved to the future", Done(), Now.AddDays(1), null, () => [Loads(["100", "105"])]);
        yield return Of("A done session, too old a date", Done(), new DateTime(1999, 1, 1), null, () => [Loads(["100", "105"])]);
        yield return Of("Every part removed", Done(), earlier, null, () => []);

        // A benchmark keeps its mark, and loses it with its type.
        var fran = Benchmarks.Find("fran")!;
        var attempt = () => Session(earlier, MadeUp.ForTime("10", "5:00", Line("Thruster", "21", ("kg", "43")), Line("Pull-up", "21")) with { BenchmarkKey = fran.Key, BenchmarkVersion = "rx" });
        yield return Of("A benchmark saved as it was", attempt(), earlier, null);
        var marked = attempt();
        yield return Of("A benchmark with another time", marked, earlier, null, () => [.. marked.Parts.Select(p => Timed(PartForm.From(p)))]);
    }

    private static Session Saved(string name) => Sessions().Concat(SessionForms.MoreSessions()).First(s => s.Name == name).Session;

    private static PartForm Timed(PartForm form)
    {
        form.TimeMin = "4";
        form.TimeSec = "30";
        return form;
    }

    private static RepMaxRecord Squat(int reps, decimal loadKg, DateOnly on, Guid? sessionId = null) =>
        RepMaxRecord.Create(MadeUp.Lift("Back squat").Id, new(reps, loadKg, on, null), Created, sessionId);

    private static PartForm Loads(string[] loads) => new()
    {
        Type = "strength",
        Lifts = [MadeUp.Lift("Back squat").Id.ToString()],
        ForceCapMin = "15",
        Sets = [.. loads.Select(load => new SetForm { Reps = "3", Load = load })],
    };

    private static PartForm Words() => new() { Type = "free_form", Description = "Footing" };

    private static PartForm Scored() => new() { Type = "amrap", DurationMin = "10", Rounds = "5", ExtraReps = "0", Movements = [Movement("Burpee").Id.ToString()], Reps = ["10"] };

    private static PartForm Unscored() => new() { Type = "amrap", DurationMin = "10", Movements = [Movement("Burpee").Id.ToString()], Reps = ["10"] };

    private static Case Of(string name, Session session, DateTime performed, int? rpe, Func<List<PartForm>>? parts = null, RepMaxRecord[]? records = null, string? notes = null, string? minutes = null)
    {
        var posted = parts?.Invoke() ?? [.. session.Parts.OrderBy(p => p.Position).Select(PartForm.From)];
        records ??= [];
        var athlete = Athlete.FirstSignIn("https://login.example", "made-up", "Made up", Created);
        athlete.ChooseDefaults(50, 15, 16);
        var input = new
        {
            session,
            performed = performed.ToString("yyyy-MM-dd'T'HH:mm", CultureInfo.InvariantCulture),
            notes,
            rpe,
            durationMinutes = minutes,
            parts = posted.Select(SessionForms.Shown).ToList(),
            records,
            defaults = new { athlete.DefaultBoxCm, athlete.DefaultDumbbellKg, athlete.DefaultKettlebellKg },
            now = Instant,
            localNow = Now.ToString("yyyy-MM-dd'T'HH:mm:ss", CultureInfo.InvariantCulture),
        };
        return new(name, input, () =>
        {
            var validating = session.IsPlanned && session.PerformedOn <= Today;
            foreach (var form in posted)
            {
                form.ShareUnits();
                form.OneQuantityPerLine(Choices, athlete.DefaultFor);
            }

            var (value, errors) = SessionInput.Validate(performed, notes, [.. posted.Select(f => f.ToFields(Choices))], Now, planned: session.IsPlanned && !validating, canPlan: validating, Benchmarks);
            if (value is null)
            {
                return new { recorded = (object?)null, errors };
            }

            session.Replace(value with { Rpe = rpe }, Instant);
            if (!session.IsPlanned && int.TryParse(minutes?.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var typed) && typed is >= 1 and <= 240)
            {
                session.TypeDuration(typed * 60, Instant);
            }

            var (removed, added) = session.IsPlanned
                ? new Domain.AutomaticPrs.Outcome([], [])
                : Domain.AutomaticPrs.Apply(session, records, Instant, Lifts);
            return new { recorded = new { movements = Array.Empty<Movement>(), session, removed, added }, errors };
        });
    }
}
