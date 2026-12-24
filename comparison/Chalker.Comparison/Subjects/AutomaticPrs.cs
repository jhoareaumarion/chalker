using Chalker.Domain;

namespace Chalker.Comparison.Subjects;

/// <summary>
/// The records that sessions make by themselves, the sets offered and those marked (ADR 0045, ADR 0060):
/// <see cref="Domain.AutomaticPrs"/>, with the sets of a Renfo then without. The C# fails on the marks of a session whose
/// record is the current PR and is of none of its sets (corrected by hand, for one): <c>marks</c> says where it does not.
/// </summary>
internal sealed class AutomaticPrs : Subject
{
    private static readonly DateTime Evening = new(2026, 12, 10, 18, 30, 0);
    private static readonly DateOnly Day = DateOnly.FromDateTime(Evening);
    private static readonly DateTimeOffset Now = new(2026, 12, 10, 20, 0, 0, TimeSpan.Zero);
    private static readonly HashSet<Guid> Lifts = [.. MadeUp.AllMovements.Where(m => m.IsLift).Select(m => m.Id)];

    protected override IEnumerable<Case> Cases()
    {
        foreach (var (name, session) in MadeUp.Sessions())
        {
            yield return Of("Ready-made: " + name, [session]);
        }

        var force = MadeUp.Session(Evening, Force("Back squat", new("3", "100"), new("3", "105"), new("1", "120"), new("5", "105"), new("5", "105"), new("2", "110"), new("1", "200", Warmup: true), new("1", "150", Failed: true)), MadeUp.Force("Deadlift", ("5", "140")));
        yield return Of("The heaviest set of each lift and rep count", [force], Record("Back squat", 3, 102.5m, 30));
        yield return Of("A set equal to the PR, and one a hundredth above", [force], Record("Back squat", 3, 105, 30), Record("Back squat", 1, 119.99m, 30), Record("Deadlift", 5, 140, 0));
        yield return Of("Only the PR of its date or before is to beat", [force], Record("Back squat", 1, 130, -1), Record("Back squat", 3, 110, 0), Record("Deadlift", 1, 200, 30));
        yield return Of("The records it made, saved again", [force], Record("Back squat", 3, 105, 0, force), Record("Back squat", 1, 125, 0, force), Record("Back squat", 5, 100, 0, force), Record("Deadlift", 5, 140, 0, force), Record("Deadlift", 3, 100, 0, force), Record("Clean", 1, 80, 0, force), Record("Clean", 1, 90, 0));
        yield return Of("A record removed is not the PR to beat", [force], Record("Back squat", 1, 125, 0, force), Record("Back squat", 1, 110, 50));
        yield return Of("A record of the session beaten since by another", [force], Record("Back squat", 1, 120, 0, force), Record("Back squat", 1, 125, -10));
        yield return Of("A record of the session equal to an older one", [force], Record("Back squat", 1, 120, 0, force), Record("Back squat", 1, 120, 10));

        var declined = MadeUp.Session(Evening, Force("Back squat", new("3", "105"), new("3", "100")), MadeUp.Renfo("1", MadeUp.Line("Deadlift", "5", ("kg", "100")) with { MoreSets = [MadeUp.Set("5", ("kg", "90"))] }));
        ((StrengthPart)declined.Parts[0]).Sets[0].DeclinePr();
        declined.Parts[1].Movements[0].DeclinePr();
        yield return Of("The heaviest set declined: a lighter one is not offered in its place", [declined]);

        var renfo = MadeUp.Session(Evening, MadeUp.Renfo("3",
            MadeUp.Line("Deadlift", "5", ("kg", "100")) with { MoreSets = [MadeUp.Set("5", ("kg", "110")), MadeUp.Set("3", ("kg", "110")), MadeUp.Set("4", ("kg", "150"))] },
            MadeUp.Line("Back squat", "5", ("kg", "60")) with { Warmup = true },
            new LineFields(MadeUp.Lift("Front squat").Id, "5", [new("kg", "32", Pair: true)]),
            MadeUp.Line("Bench press", "5"),
            MadeUp.Line("Hip thrust", null, ("kg", "100"), ("s", "30")),
            MadeUp.Line("Pendlay row", "5", ("kg", "80")),
            MadeUp.Line("Deadlift", "5", ("kg", "110"))));
        yield return Of("The sets of a Renfo", [renfo], Record("Deadlift", 3, 105, 30));
        yield return Of("The first set in the order of the lines is marked", [renfo], Record("Deadlift", 5, 110, 0, renfo));

        var wods = MadeUp.Session(Evening,
            MadeUp.Amrap("10", "5", "0", MadeUp.Line("Deadlift", "5", ("kg", "100"))),
            MadeUp.ForTime("10", "8:00", MadeUp.Line("Clean", "1", ("kg", "90"))),
            MadeUp.Emom("60", "10", "30", MadeUp.Line("Snatch", "3", ("kg", "60"))));
        yield return Of("A WOD never records anything", [wods]);
        yield return Of("A record linked to a WOD goes", [wods], Record("Deadlift", 5, 100, 0, wods));

        var both = MadeUp.Session(Evening, MadeUp.Renfo("1", MadeUp.Line("Deadlift", "5", ("kg", "110"))), MadeUp.Force("Deadlift", ("5", "110"), ("5", "105")));
        both.Parts.Reverse();
        yield return Of("The same load in two parts: the first part, whatever their order in the list", [both]);
        yield return Of("Two parts, the mark", [both], Record("Deadlift", 5, 110, 0, both));

        yield return Of("A plan", [MadeUp.Plan(Evening, MadeUp.Force("Back squat", ("1", "100")))]);
        yield return Of("The oldest session first, then the earliest of a day",
            [
                MadeUp.Session(Evening, MadeUp.Force("Back squat", ("1", "120"))),
                MadeUp.Session(Evening.AddDays(-3), MadeUp.Force("Back squat", ("1", "100"))),
                MadeUp.Session(Evening.AddHours(-4), MadeUp.Force("Back squat", ("1", "110"))),
                MadeUp.Plan(Evening.AddDays(-4), MadeUp.Force("Back squat", ("1", "90"))),
            ], Record("Back squat", 1, 95, 3), Record("Back squat", 1, 105, 0));
    }

    private static PartFields Force(string lift, params SetFields[] sets) => MadeUp.Force(lift) with { Sets = sets };

    private static RepMaxRecord Record(string lift, int reps, decimal loadKg, int daysAgo, Session? session = null) =>
        RepMaxRecord.Create(MadeUp.Lift(lift).Id, new(reps, loadKg, Day.AddDays(-daysAgo), null), MadeUp.Created, session?.Id);

    private static Case Of(string name, Session[] sessions, params RepMaxRecord[] records) => new(name, new { sessions, records, now = Now, lifts = Lifts }, () => new
    {
        withLifts = Told(sessions, records, Lifts),
        without = Told(sessions, records, null),
        addedAll = AddAll(sessions, records),
        declined = Decline(sessions, records),
    });

    private static object Told(Session[] sessions, RepMaxRecord[] records, HashSet<Guid>? lifts) => new
    {
        offers = Offers(sessions, records, lifts),
        sessions = sessions.Select(s => new
        {
            outcome = Domain.AutomaticPrs.Apply(s, records, Now, lifts),
            fromOffers = Domain.AutomaticPrs.OffersOf(s, records, lifts).Select(o => Domain.AutomaticPrs.Create(s, o.Set, Now)).ToList(),
        }).ToList(),
        marked = sessions.Select(s => Domain.AutomaticPrs.Marked(s, records, lifts)).ToList(),
    };

    /// <summary>« Add all » of the page of the offers: the oldest session first, a record added being the PR of the next ones.</summary>
    private static List<RepMaxRecord> AddAll(Session[] sessions, RepMaxRecord[] records)
    {
        var all = records.ToList();
        foreach (var session in sessions.Where(s => !s.IsPlanned).OrderBy(s => s.PerformedOn).ThenBy(s => s.PerformedAt))
        {
            foreach (var offer in Domain.AutomaticPrs.OffersOf(session, all, Lifts).ToList())
            {
                if (Domain.AutomaticPrs.Create(session, offer.Set, Now) is { } record)
                {
                    all.Add(record);
                }
            }
        }

        return all[records.Length..];
    }

    private static object[] Offers(Session[] sessions, RepMaxRecord[] records, HashSet<Guid>? lifts) =>
        [.. Domain.AutomaticPrs.Offers(sessions, records, lifts).Select(o => new
        {
            sessionId = o.Session.Id,
            partId = o.Part.Id,
            set = new { o.Set.Id, o.Set.MovementId, o.Set.Reps, o.Set.LoadKg, o.Set.Order, o.Set.PrDeclined },
            o.PrAtDate,
        })];

    /// <summary>What is left once the first offer is declined. Run last: it changes the session, so every list before it is made at once.</summary>
    private static object? Decline(Session[] sessions, RepMaxRecord[] records)
    {
        if (Domain.AutomaticPrs.Offers(sessions, records, Lifts) is not [var offer, ..])
        {
            return null;
        }

        offer.Set.Decline();
        return new { session = offer.Session, offers = Offers(sessions, records, Lifts) };
    }
}
