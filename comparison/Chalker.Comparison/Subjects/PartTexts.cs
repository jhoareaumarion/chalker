using System.Text.Json;
using Chalker.Domain;
using Chalker.Web.Pages.Sessions;

namespace Chalker.Comparison.Subjects;

/// <summary>
/// A session in words, as the pages of the site write them (<see cref="PartText"/>), with the texts of its resource files:
/// each part by itself, its tiles, the line that sums the session up and the text that an athlete copies.
/// </summary>
internal sealed class PartTexts : Subject
{
    private static readonly DateTime At = new(2026, 12, 10, 18, 30, 0);

    protected override IEnumerable<Case> Cases()
    {
        foreach (var (name, session) in MadeUp.Sessions())
        {
            yield return Of(name, session);
            yield return Of($"{name}, without the warm-ups", session, warmups: false);
        }

        foreach (var (form, session, interval) in Forms())
        {
            foreach (var movement in new[] { "DB Row", "Run" })
            {
                yield return Of($"One set of {movement} in {form}", SessionTextData.With(session(), movement, SessionTextData.OneSet.Select(set => new[] { set }), interval));
                yield return Of($"Several sets of {movement} in {form}", SessionTextData.With(session(), movement, SessionTextData.SeveralSets, interval));
            }
        }

        yield return Of("Several sets, without the warm-ups", SessionTextData.With(MadeUp.Session(At, MadeUp.Renfo("1", MadeUp.Line("DB Row", "1"))), "Walking lunge", SessionTextData.SeveralSets), warmups: false);

        foreach (var (name, parts) in Scores())
        {
            yield return Of(name, MadeUp.Session(At, parts));
        }

        var rests = MadeUp.Session(At, MadeUp.Renfo("1", MadeUp.RestLine("1:00", "1:00", "1:30", "0:05"), MadeUp.RestLine("2:00", "2:00", "2:00"), MadeUp.RestLine("0:30", "0:30"), MadeUp.Line("Burpee", "10")));
        SessionTextData.Set(rests.Parts[0].Movements.Single(m => m is { Position: 0, SetPosition: 3 }), nameof(PartMovement.RestSeconds), null);
        yield return Of("Rests alike, others, and one without its time", rests);

        // The site refuses it: only a phone that kept it so could show it.
        var twice = MadeUp.Session(At, MadeUp.Renfo("1", MadeUp.Line("Ring row", "8") with { Block = 0 }, MadeUp.Line("Push-up", "8") with { Block = 1 }) with { BlockRounds = ["3", "2"] });
        SessionTextData.Set(twice.Parts[0], nameof(SessionPart.Times), (short)2);
        yield return Of("A Renfo in blocks done twice", twice);

        // Before its cap was asked, a Force part had none.
        var uncapped = MadeUp.Session(At, MadeUp.Force("Deadlift", ("5", "100")));
        SessionTextData.Set(uncapped.Parts[0], nameof(StrengthPart.CapSeconds), null);
        yield return Of("A Force part without a cap", uncapped);

        foreach (var benchmark in MadeUp.Benchmarks.All)
        {
            foreach (var version in benchmark.Versions)
            {
                PartFields part = benchmark.Type switch
                {
                    PartType.Amrap => MadeUp.Amrap("20", "5", "3", MadeUp.Line("Ring row", "5")),
                    PartType.Emom => MadeUp.Emom("60", "30", "400", MadeUp.Line("Ring row", "5")),
                    _ => MadeUp.ForTime("12", "5:12", MadeUp.Line("Ring row", "21"), MadeUp.Line("Run", null, ("m", "400"))),
                };
                var session = MadeUp.Session(At, part with { Times = version.Level == BenchmarkLevel.Rx ? "2" : "1" });
                session.MarkPart(0, benchmark, version.Level, MadeUp.Created);
                yield return Of($"{benchmark.Name}, {version.Level}", session, changes: [new(PrescriptionChange.Movement, 0, "Pull-up"), new(PrescriptionChange.Quantity, 1, "Run", 200, QuantityUnit.M)]);
            }
        }

        foreach (var change in Enum.GetValues<PrescriptionChange>())
        {
            var session = MadeUp.Session(At, MadeUp.ForTime("12", "5:12", MadeUp.Line("Thruster", "21", ("kg", "40")), MadeUp.Line("Run", null, ("m", "400")), MadeUp.Line("Pull-up", "9")));
            session.MarkPart(0, MadeUp.Benchmarks.Find("fran"), BenchmarkLevel.Rx, MadeUp.Created);
            yield return Of($"A part of a benchmark with a change: {change}", session, changes: [new(change, 0, "Thruster"), new(change, 1, "Row erg"), new(change, 2, "Ring row")]);
        }

        var unknown = MadeUp.Session(At, MadeUp.ForTime("12", "5:12", MadeUp.Line("Thruster", "21")), MadeUp.ForTime("12", "5:12", MadeUp.Line("Thruster", "21")));
        unknown.MarkPart(0, MadeUp.Benchmarks.Find("fran"), BenchmarkLevel.Rx, MadeUp.Created);
        unknown.MarkPart(1, MadeUp.Benchmarks.Find("fran"), BenchmarkLevel.Rx, MadeUp.Created);
        SessionTextData.Set(unknown.Parts[0], nameof(SessionPart.BenchmarkKey), "no-longer");
        SessionTextData.Set(unknown.Parts[1], nameof(SessionPart.BenchmarkKey), "cindy");
        yield return Of("A benchmark that the catalogue has not, and one of another type", unknown);

        // One session a month, on the 1st and on a day of two digits: the date that opens the text.
        foreach (var month in Enumerable.Range(1, 12))
        {
            yield return Of($"In month {month}", MadeUp.Session(new(2026, month, month % 2 == 0 ? 1 : 28, 9, 5, 0), MadeUp.FreeForm("Footing")));
        }

        foreach (var skillset in MadeUp.Skills.Skillsets)
        {
            var plan = Renfo();
            plan.PlanFor([skillset.Skills[0]], "mvp-floor");
            yield return Of($"A Renfo planned for the skillset {skillset.Key}", plan);
        }

        var several = Renfo();
        several.PlanFor([MadeUp.Skills.Skillsets[^1].Skills[0], MadeUp.Skills.Skillsets[0].Skills[0]], "mvp-floor");
        yield return Of("A Renfo planned for skills of two skillsets, the last first", several);
        var lifts = Renfo();
        lifts.PlanForLifts([MadeUp.Lift("Deadlift").Id, MadeUp.Lift("Back squat").Id], "mvp-floor");
        yield return Of("A Renfo planned for two lifts", lifts);

        int[] seconds = [0, 5, 59, 60, 61, 90, 600, 725, 3599, 3600, 7200];
        yield return new("Durations", new { seconds }, () => seconds.Select(s => new { duration = PartText.Duration(s), minutes = PartText.Minutes(s) }));
    }

    private static Session Renfo() => MadeUp.Plan(At, MadeUp.Rest("2"), MadeUp.Renfo("2", MadeUp.Line("Ring row", "8")), MadeUp.Force("Deadlift", ("5", "100")), MadeUp.Renfo("1", MadeUp.Line("Push-up", "8")));

    /// <summary>A part of each form a line reads, whose lines are replaced.</summary>
    private static IEnumerable<(string Form, Func<Session> Session, int? Interval)> Forms()
    {
        var any = MadeUp.Line("Burpee", "1");
        yield return ("a Renfo", () => MadeUp.Session(At, MadeUp.Renfo("1", any)), null);
        yield return ("an AMRAP", () => MadeUp.Session(At, MadeUp.Amrap("12", "5", "0", any)), null);
        yield return ("an EMOM in turn", () => MadeUp.Session(At, MadeUp.Emom("60", "10", "50", any)), 90);
        yield return ("an EMOM of minutes", () => MadeUp.Session(At, MadeUp.Emom("60", "10", "50", any)), 60);
    }

    /// <summary>Every score, with one and several, and every duration.</summary>
    private static IEnumerable<(string Name, PartFields[] Parts)> Scores()
    {
        var line = MadeUp.Line("Burpee", "10");
        var alone = MadeUp.Line("Burpee", null);
        var capped = MadeUp.ForTime("9", null, line) with { Outcome = ForTimeOutcome.Capped };
        yield return ("Scores of AMRAP", [MadeUp.Amrap("12", "0", "1", line), MadeUp.Amrap("12", "0", "2", line), MadeUp.Amrap("12", "1", "0", line), MadeUp.Amrap("12", "1", "1", line), MadeUp.Amrap("8", "0", "41", alone),
            MadeUp.Amrap("12", "4", "7", line) with { DurationSeconds = "30", Times = "3" }, MadeUp.Amrap("8", "0", "41", MadeUp.Line("Run", null, ("m", "400")) with { BuyIn = true }, MadeUp.Line("Thruster", null, ("kg", "40")))]);
        yield return ("Scores of For Time", [MadeUp.ForTime(null, "0:59", line), MadeUp.ForTime("12", "10:05", line), capped with { RepsMissing = "1" }, capped with { RepsMissing = "2" }, capped with { RepsAtCap = "1" }, capped with { RepsAtCap = "2" }, capped with { RepsAtCap = "0" },
            MadeUp.ForTime("12", "5:12", line) with { BlockRounds = ["1"] }, MadeUp.ForTime("12", "5:12", line with { Block = 0 }, line with { Block = 1 }, line with { Block = 2 }) with { BlockRounds = ["1", "1", "3"] }]);
        yield return ("Scores of EMOM", [MadeUp.Emom("60", "10", "1", line), MadeUp.Emom("90", "9", "2", line) with { Times = "2" }, MadeUp.Emom("45", "3", "30", line)]);
        yield return ("Force parts", [MadeUp.Force("Deadlift", ("5", "62,5"), ("5", "62,5"), ("1", "0,25")) with { Times = "2" },
            MadeUp.Force("Deadlift", ("5", "100")) with { Sets = [new("5", "100", Warmup: true, Failed: true), new("5", "110", Failed: true), new("3", "110", Failed: true)] },
            MadeUp.Force("Deadlift", ("1", "95"), ("8", "95")),
            MadeUp.Force("Deadlift", ("5", "100")) with { Sets = [new("5", "100"), new("3", "100"), new("3", "100"), new("1", "120", Failed: true)], Warmup = true }]);
        yield return ("Renfo in blocks of movements without reps", [MadeUp.Renfo("1", alone with { Block = 0 }, MadeUp.Line("Run", null, ("m", "400")) with { Block = 0 }, line with { Block = 1 }) with { BlockRounds = ["3", "1"], Description = " Lent \n\nAu calme" }]);
    }

    private static Case Of(string name, Session session, bool warmups = true, PrescriptionDifference[]? changes = null)
    {
        var maxes = session.Parts.SelectMany(p => p.Movements.Select(m => m.MovementId).Concat((p as StrengthPart)?.Sets.Select(s => s.MovementId) ?? [])).Distinct()
            .Where((_, i) => i % 3 != 2).ToDictionary(id => id, _ => 100m);
        return new(name, new { session, warmups, changes, maxes }, () => Written(session, SessionTextData.Words(warmups), changes, maxes));
    }

    private static object Written(Session session, PartText words, PrescriptionDifference[]? changes, Dictionary<Guid, decimal> maxes)
    {
        var parts = session.Parts.OrderBy(p => p.Position).ToList();
        var lifts = session.PlannedLifts.Select(id => MadeUp.AllMovements.Single(m => m.Id == id).Name).ToList();
        var texts = SessionTextData.Texts<Web.Resources.Sessions>();
        var views = maxes.ToDictionary(m => m.Key, m => new LiftMaxView(new(m.Value, OneRepMaxSource.Recorded, null!, false), ""));
        return new
        {
            // Detail.cshtml: what its « Copier la séance » copies.
            copied = words.Shared($"{SessionDate.Heading(session.PerformedOn, texts["List.Date"])} · {string.Join(" + ", words.Names(session.PlannedSkills, lifts, parts, words.Title))}", session, _ => changes),
            renfo = words.RenfoName(session.PlannedSkills, lifts),
            types = words.Names(session.PlannedSkills, lifts, parts, words.Type),
            summary = SessionSummary.Of(session, SessionTextData.Texts<Web.Resources.Common>(), words),
            figures = MovementTiles.Names(parts),
            parts = parts.Select(part => new
            {
                title = words.Title(part),
                score = words.Score(part),
                contents = words.Contents(part),
                headings = words.Headings(part).OrderBy(h => h.Key).Select(h => new { at = h.Key, title = h.Value }),
                cut = PartText.Intervals(part) is { } cut ? new { count = cut.Count, seconds = cut.Seconds } : null,
                loaded = part.Lines().Select(sets => PartText.Loaded(sets).Select(l => new { l.Text, l.Reps, l.LoadKg })),
                tiles = MovementTiles.Of(part, views, words, changes).Select(t => new
                {
                    t.Name,
                    t.Scheme,
                    t.Extra,
                    t.NameChanged,
                    t.SchemeChanged,
                    t.ExtraChanged,
                    t.Side,
                    effort = t.Effort is { } effort ? new { effort.Percent, effort.Zone } : null,
                }),
            }),
        };
    }
}

/// <summary>
/// The texts of the app that are those of the site, read by their keys in the files of the app: a text that changes on one
/// side alone is seen, even one that no other case writes.
/// </summary>
internal sealed class SiteTexts : Subject
{
    protected override IEnumerable<Case> Cases()
    {
        yield return Of("partText", key => SessionTextData.Texts<Web.Resources.Sessions>()[key]);
        yield return Of("skillsets", key => SessionTextData.Texts<Web.Resources.Skills>()["Skillset." + key]);
        yield return Of("muscles", key => SessionTextData.Texts<Web.Resources.Prs>()[key]);
        yield return Of("skillPages", key => SessionTextData.Texts<Web.Resources.Skills>()[key]);
        yield return Of("sessions", key => SessionTextData.Texts<Web.Resources.Sessions>()[key]);
        // « Sexe » is asked on a page of a benchmark with the words of Profil.
        yield return Of("benchmarks", key => key.StartsWith("Sex.", StringComparison.Ordinal) ? SessionTextData.Texts<Web.Resources.Profile>()[key] : SessionTextData.Texts<Web.Resources.Sessions>()[key]);
        yield return Of("trends", key => SessionTextData.Texts<Web.Resources.Sessions>()[key]);
    }

    // The app has texts of its own, that the site does not: its tests list them.
    private static Case Of(string file, Func<string, Microsoft.Extensions.Localization.LocalizedString> read)
    {
        using var texts = JsonDocument.Parse(File.ReadAllText(Path.Combine(Repository.Root, "app", "src", "texts", file + ".fr.json")));
        string[] keys = [.. texts.RootElement.EnumerateObject().Select(t => t.Name).Where(key => !read(key).ResourceNotFound)];
        return new(file, new { file, keys }, () => keys.Select(key => read(key).Value));
    }
}
