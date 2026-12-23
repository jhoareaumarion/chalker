using Chalker.Domain;

namespace Chalker.Comparison.Subjects;

/// <summary>
/// How hard each Force set of an athlete's sessions was, against the 1RM of its day (ADR 0020, ADR 0021):
/// <see cref="SetEffort"/>. The sessions are whole, with every type of part.
/// </summary>
internal sealed class SetEfforts : Subject
{
    private static readonly Movement BackSquat = MadeUp.Lift("Back squat");
    private static readonly Movement Clean = MadeUp.Lift("Clean");
    private static readonly Movement PullUp = MadeUp.Movement("Pull-up");
    private static readonly Movement Row = MadeUp.Movement("Row");
    private static readonly Movement Lunge = MadeUp.Movement("Dumbbell lunge");
    private static readonly Movement Rest = MadeUp.Movement("Rest");

    protected override IEnumerable<Case> Cases()
    {
        yield return Of("A new athlete", [], []);
        yield return Of("Sessions without a record", [], [MadeUp.Session(At(12, 10, 18), Force(BackSquat, ("5", "80")))]);
        yield return Of("Records without a session", [MadeUp.Record(BackSquat, 1, 120, new(2026, 12, 1))], []);

        yield return Of("A session of every type of part",
            [MadeUp.Record(BackSquat, 5, 100, new(2026, 11, 2)), MadeUp.Record(Clean, 1, 82.5m, new(2026, 11, 3))],
            [MadeUp.Session(At(12, 10, 18), EveryType())]);

        yield return Of("From an empty load to more than the max",
            [MadeUp.Record(BackSquat, 3, 100, new(2026, 11, 2))],
            [
                MadeUp.Session(At(12, 11, 18), Force(BackSquat, ("5", "0"), ("20", "0,01"), ("1", "500"), ("1", "110"), ("1", "110,01"), ("2", "110"))),
                MadeUp.Session(At(12, 12, 18), Force(BackSquat, ("1", "82,5"), ("3", "92,5"), ("5", "92,5"), ("5", "87,5"), ("8", "87,5"), ("10", "85"), ("12", "72,25"), ("20", "61,3"))),
            ]);

        // 30 x (max / load - 1) is 2.5, then 8.5: the C# rounds a half away from zero, to 3 and 9.
        yield return Of("Possible reps that fall on a half",
            [MadeUp.Record(BackSquat, 1, 130, new(2026, 11, 2)), MadeUp.Record(Clean, 1, 77, new(2026, 11, 2))],
            [MadeUp.Session(At(12, 11, 18), Force(BackSquat, ("1", "120"), ("5", "120")), Force(Clean, ("7", "60"), ("11", "60")))]);

        // 5, 10 and 11 reps in reserve: the last ones of each factor.
        yield return Of("Each step of the factor",
            [MadeUp.Record(BackSquat, 1, 100, new(2026, 11, 2))],
            [MadeUp.Session(At(12, 11, 18), Force(BackSquat, ("11", "66,67"), ("10", "66,67"), ("5", "66,67"), ("4", "66,67")))]);

        yield return Of("A record made between two sessions, around midnight",
            [MadeUp.Record(BackSquat, 1, 100, new(2026, 12, 10)), MadeUp.Record(BackSquat, 1, 110, new(2026, 12, 11))],
            [
                MadeUp.Session(new(2026, 12, 10, 23, 59, 0), Force(BackSquat, ("3", "95"))),
                MadeUp.Session(new(2026, 12, 11, 0, 0, 0), Force(BackSquat, ("3", "95"))),
            ]);
    }

    private static Case Of(string name, RepMaxRecord[] records, Session[] sessions) => new(name, new { records, sessions }, () =>
        sessions.Select(session => session.Parts.OfType<StrengthPart>().SelectMany(p => p.Sets).Select(set =>
        {
            var max = Domain.OneRepMaxes.Of(set.MovementId, records, new Dictionary<Guid, decimal>(), session.PerformedOn);
            return max is null ? null : new
            {
                percent = SetEffort.PercentOfMax(set.LoadKg, max),
                repsInReserve = SetEffort.RepsInReserve(set.Reps, set.LoadKg, max),
                zone = SetEffort.Zone(set.Reps, set.LoadKg, max),
                factor = SetEffort.Factor(SetEffort.RepsInReserve(set.Reps, set.LoadKg, max)),
            };
        })));

    private static DateTime At(int month, int day, int hour) => new(2026, month, day, hour, 30, 0);

    private static PartFields Force(Movement lift, params (string Reps, string Load)[] sets) =>
        new(PartType.Strength, null, CapMinutes: "20", Lifts: [lift.Id], Sets: [.. sets.Select(s => new SetFields(s.Reps, s.Load))]);

    private static PartFields[] EveryType() =>
    [
        new(PartType.FreeForm, "Mobilité, 10 minutes"),
        new(PartType.Strength, null, CapMinutes: "20", Lifts: [BackSquat.Id, Clean.Id],
            Sets: [new("5", "60", Warmup: true), new("5", "95"), new("3", "105", Failed: true), new("2", "75", Lift: 1, RepsInReserve: 2)]),
        new(PartType.Rest, null, Rest: "3:00"),
        new(PartType.Amrap, "Au tableau", DurationMinutes: "12", Rounds: "4", ExtraReps: "7", TotalRound: true,
            Movements: [new(PullUp.Id, "10"), new(Row.Id, null, [new("cal", "12,5")])]),
        new(PartType.ForTime, null, CapMinutes: "15", Outcome: ForTimeOutcome.Finished, TimeMinutes: "11", TimeSeconds: "42", BlockRounds: ["3", "2"],
            Movements: [new(PullUp.Id, "15", Block: 0), new(Row.Id, null, [new("m", "500")], Block: 1)]),
        new(PartType.Emom, null, IntervalSeconds: "60", IntervalCount: "10", TotalReps: "50", Movements: [new(PullUp.Id, "5")]),
        new(PartType.Accessory, null, Times: "3",
            Movements: [new(Lunge.Id, "12", [new("kg", "22,5", Pair: true)], MoreSets: [new("10", [new("kg", "25", Pair: true)])]), new(Rest.Id, "1:00", IsRest: true)]),
    ];
}
