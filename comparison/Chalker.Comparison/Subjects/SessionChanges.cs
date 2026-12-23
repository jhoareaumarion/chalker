using Chalker.Domain;
using static Chalker.Comparison.MadeUp;

namespace Chalker.Comparison.Subjects;

/// <summary>What makes and changes a session: a plan done keeps its sets as they were planned.</summary>
internal sealed class SessionChanges : Subject
{
    private static readonly DateTime At = new(2026, 12, 10, 18, 30, 0);

    private static readonly DateTimeOffset Now = new(2026, 12, 11, 7, 45, 30, TimeSpan.Zero);

    private static readonly TimeSpan Second = TimeSpan.FromSeconds(1);

    protected override IEnumerable<Case> Cases() =>
    [
        .. Made(), .. Replaced(), .. Finished(), .. Scored(), .. Timed(), .. Marked(), .. Planned(), .. Reminded(),
    ];

    private static string? Text(int? value) => value?.ToString(System.Globalization.CultureInfo.InvariantCulture);

    private static SessionInput.Valid Input(DateTime at, bool planned, int? rpe, params PartFields[] parts) =>
        SessionInput.Validate(at, "Notes", parts, now: planned ? at.Date : at, planned).Value! with { Rpe = rpe };

    private static IEnumerable<Case> Made()
    {
        foreach (var (planned, rpe) in new (bool, int?)[] { (false, null), (false, 0), (false, 1), (false, 10), (false, 11), (true, 5) })
        {
            var input = Input(At, planned, rpe, FreeForm("Footing"), Rest("2"), Renfo("2", Line("DB Row", "5", ("kg", "20"))));
            yield return new($"Created: {(planned ? "a plan" : "a session")} rated {Text(rpe) ?? "nothing"}", new { input, now = Now }, () => Domain.Session.Create(input, Now));
        }
    }

    private static Session PlanOfAll() => Plan(At,
        Force("Clean", ("3", "60"), ("2", "70")) with { Sets = [new("3", "60", Warmup: true), new("2", "70")] },
        Renfo("2", new LineFields(Movement("Farmer carry").Id, null, [new("kg", "24", Pair: true), new("s", "30")]), RestLine("1:00"), Line("Ring row", "8")) with { Warmup = true },
        FreeForm("Étirements"),
        Amrap("10", null, null, Line("Burpee", "10")),
        Renfo("1", Line("Pendlay row", "8", ("kg", "50")) with { Warmup = true, MoreSets = [Set("6", ("kg", "52,5"))] }));

    private static IEnumerable<Case> Replaced()
    {
        foreach (var (name, session, input, held) in new (string, Session, SessionInput.Valid, Dictionary<int, int>?)[]
        {
            ("a plan done as another", PlanOfAll(), Input(At, false, 8, FreeForm("Footing")), null),
            ("a plan done, with what was held", PlanOfAll(), Input(At, false, null, FreeForm("Footing")), new() { [2] = 41, [3] = 5, [99] = 7 }),
            ("a plan still planned", PlanOfAll(), Input(At, true, 8, FreeForm("Footing")), null),
            ("a session done, corrected", Timed(PlanDone()), Input(At, false, 3, FreeForm("Footing"), FreeForm("Marche")), new() { [0] = 9 }),
            ("a session done with sets, corrected", Session(At, Renfo("1", Line("Burpee", "5"))), Input(At, false, 3, FreeForm("Footing")), null),
            ("a session done, made a plan", Timed(PlanDone()), Input(At, true, 3, FreeForm("Footing")), null),
            ("a plan reminded, at the same time", ReminderSent(PlanOfAll()), Input(At, true, null, FreeForm("Footing")), null),
            ("a plan reminded, on another day", ReminderSent(PlanOfAll()), Input(At.AddDays(1), true, null, FreeForm("Footing")), null),
            ("a plan reminded, at another time", ReminderSent(PlanOfAll()), Input(At.AddMinutes(1), true, null, FreeForm("Footing")), null),
        })
        {
            yield return new("Replaced: " + name, new { session, input, now = Now, held }, () =>
            {
                session.Replace(input, Now, held);
                return session;
            });
        }
    }

    private static Session PlanDone()
    {
        var session = Plan(At, Renfo("1", Line("Burpee", "5")));
        session.Replace(Input(At, false, 6, FreeForm("Footing")), Created);
        return session;
    }

    private static Session Timed(Session session)
    {
        session.TypeDuration(3000, Created);
        return session;
    }

    private static Session ReminderSent(Session session)
    {
        foreach (var property in (string[])[nameof(Domain.Session.RemindedBeforeAt), nameof(Domain.Session.RemindedAfterAt)])
        {
            typeof(Domain.Session).GetProperty(property)!.SetValue(session, Created);
        }

        return session;
    }

    /// <summary>A plan done as written, by the end of its run: its state, and the marks and the score of its parts.</summary>
    private static IEnumerable<Case> Finished()
    {
        var amrap = Amrap("10", null, null, Line("Burpee", "10"));
        var forTime = ForTime("10", null, Line("Burpee", "10"));
        var emom = Emom("60", "10", null, Line("Burpee", "10"));
        foreach (var (name, plan, scored) in new (string, PartFields[], PartFields[])[]
        {
            ("without a WOD", [Renfo("2", Line("Plank", null, ("s", "30")), RestLine("1:00"))], []),
            ("an AMRAP", [amrap], [amrap with { Rounds = "4", FullRound = false, Movements = [Line("Burpee", "10") with { LastRound = "3" }] }]),
            ("a For Time finished", [forTime], [forTime with { Outcome = ForTimeOutcome.Finished, TimeMinutes = "9" }]),
            ("a For Time capped", [forTime], [forTime with { Outcome = ForTimeOutcome.Capped, RepsMissing = "9" }]),
            ("a For Time capped, in reps done", [forTime], [forTime with { Outcome = ForTimeOutcome.Capped, RepsAtCap = "9" }]),
            ("an EMOM", [emom], [emom with { TotalReps = "88" }]),
        })
        {
            var session = Plan(At, plan);
            var scores = scored.Length == 0 ? [] : Input(At, false, null, scored).Parts.Select((part, i) => (part, i)).ToDictionary(p => p.i, p => p.part);
            var steps = SessionRun.Steps(session);
            var results = steps.Select((step, i) => (step, i)).Where(s => s.step.Kind != RunStepKind.Rest).ToDictionary(s => s.i, s => new RunResult(s.step.Reps, s.step.LoadKg, s.i == 0 ? 33 : null));
            yield return new($"Completed: {name}", new { session, scores = scores.Values, now = Now, held = new Dictionary<int, int> { [0] = 33 } }, () =>
                SessionRun.Finish(session, results, At.AddDays(1).AddMinutes(-20).AddSeconds(15), Now, scores: scores) ? session : throw new InvalidOperationException(name));
        }

        // Of a part changed since, the marks of the plan are kept.
        foreach (var (name, plan) in new[]
        {
            ("of a photo", Renfo("1", Line("Ring row", "8"), Line("Push-up", "5")) with { SourceText = "Au tableau" }),
            ("a warm-up", Renfo("1", Line("Ring row", "8"), Line("Push-up", "5")) with { Warmup = true }),
        })
        {
            var part = Plan(At, plan).Parts[0];
            var other = Plan(At, Renfo("1", Line("Ring row", "8")) with { Warmup = name == "of a photo" }).Parts[0];
            yield return new($"Marks kept: {name}", new { part = other, plan = part }, () =>
            {
                typeof(SessionPart).GetMethod("KeepMarks", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!.Invoke(other, [part]);
                return other;
            });
        }
    }

    private static IEnumerable<Case> Scored()
    {
        foreach (var (rounds, extraReps, lastRound) in new (int?, int?, int[]?)[] { (3, null, null), (3, 4, null), (3, 4, [1, 2]), (null, 4, [1, 2]) })
        {
            yield return new($"An AMRAP of {Text(rounds) ?? "no"} rounds and {Text(extraReps) ?? "no"} reps{(lastRound is null ? "" : ", by movement")}", new { rounds, extraReps, lastRound }, () => new AmrapPart("Texte", 600, rounds, extraReps, lastRound));
        }
    }

    private static IEnumerable<Case> Timed()
    {
        var made = new (string Name, Func<Session> Session)[]
        {
            ("a plan", PlanOfAll),
            ("done", () => Session(At, FreeForm("Footing"))),
            ("typed", () => Timed(Session(At, FreeForm("Footing")))),
            ("of a run", () => Run(Session(At, FreeForm("Footing")))),
        };
        foreach (var (name, make) in made)
        {
            foreach (var seconds in (int[])[-1, 0, 1, 3000, 86400, 86401])
            {
                yield return Changed($"Timed {seconds}: {name}", make(), new { seconds, rule = "timeRun" }, s => s.TimeRun(seconds, Now));
                yield return Changed($"Typed {seconds}: {name}", make(), new { seconds, rule = "typeDuration" }, s => s.TypeDuration(seconds, Now));
            }

            yield return Changed($"Typed duration dropped: {name}", make(), new { rule = "dropTypedDuration" }, s => s.DropTypedDuration(Now));
            foreach (var rpe in (int?[])[null, 0, 1, 10, 11])
            {
                yield return Changed($"Rated {Text(rpe) ?? "nothing"}: {name}", make(), new { rpe, rule = "rate" }, s =>
                {
                    s.Rate(rpe, Now);
                    return true;
                });
            }
        }

        var rated = Session(At, FreeForm("Footing"));
        rated.Rate(7, Created);
        yield return Changed("Rated the same", rated, new { rpe = 7, rule = "rate" }, s =>
        {
            s.Rate(7, Now);
            return true;
        });
    }

    private static Session Run(Session session)
    {
        session.TimeRun(3000, Created);
        return session;
    }

    /// <summary>A change that may be refused: then the session is as it was, and the app gives null.</summary>
    private static Case Changed(string name, Session session, object by, Func<Session, bool> change) =>
        new(name, new { session, by, now = Now }, () => new { changed = change(session) ? session : null });

    private static IEnumerable<Case> Marked()
    {
        var parts = new[] { FreeForm("Mobilité"), ForTime(null, "5:12", Line("Thruster", "21", ("kg", "43"))), Amrap("20", "12", null, Line("Pull-up", "5")) };
        var marked = Session(At, parts);
        marked.MarkPart(1, Benchmarks.Find("fran"), BenchmarkLevel.Scaled, Created);
        foreach (var (name, session, position, benchmark) in new (string, Session, int, string?)[]
        {
            ("an attempt", Session(At, parts), 1, "fran"),
            ("another type", Session(At, parts), 2, "fran"),
            ("words", Session(At, parts), 0, "fran"),
            ("no part there", Session(At, parts), 3, "fran"),
            ("no part there, to clear", Session(At, parts), 3, null),
            ("cleared", marked, 1, null),
            ("a plan", Plan(At, ForTime(null, null, Line("Thruster", "21"))), 0, "fran"),
        })
        {
            yield return Changed("Marked: " + name, session, new { position, benchmark, version = BenchmarkLevel.Rx, rule = "markPart" }, s => s.MarkPart(position, benchmark is null ? null : Benchmarks.Find(benchmark), BenchmarkLevel.Rx, Now));
        }
    }

    private static IEnumerable<Case> Planned()
    {
        string[] skills = ["ring-row", "push-up"];
        Guid[] lifts = [Lift("Clean").Id];
        foreach (var area in (string?[])[null, "mvp-floor"])
        {
            var forSkills = PlanOfAll();
            forSkills.PlanForLifts(lifts, "other");
            yield return Changed($"Planned for skills: {area ?? "no area"}", forSkills, new { skills, area, rule = "planFor" }, s =>
            {
                s.PlanFor(skills.Select(Skills.Get), area);
                return true;
            });
            var forLifts = PlanOfAll();
            forLifts.PlanFor(skills.Select(Skills.Get), "other");
            yield return Changed($"Planned for lifts: {area ?? "no area"}", forLifts, new { lifts, area, rule = "planForLifts" }, s =>
            {
                s.PlanForLifts(lifts, area);
                return true;
            });
        }
    }

    private static IEnumerable<Case> Reminded()
    {
        var start = new DateTimeOffset(2026, 12, 10, 17, 30, 0, TimeSpan.Zero);
        foreach (var (kind, session) in new[] { ("a plan", PlanOfAll()), ("a plan reminded", ReminderSent(PlanOfAll())), ("done", PlanDone()) })
        {
            foreach (var hours in (int[])[-1, 0, 1, 13])
            {
                foreach (var (side, now) in new[] { ("before", start.AddHours(hours) - Second), ("at", start.AddHours(hours)) })
                {
                    yield return new($"Reminded: {kind}, {side} {hours} h", new { session, start, now }, () => new { due = session.ReminderDue(start, now) });
                }
            }
        }
    }
}
