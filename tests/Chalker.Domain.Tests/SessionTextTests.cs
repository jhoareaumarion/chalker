namespace Chalker.Domain.Tests;

// #1000, mockup partager-seance: a session as text to paste in a message. The app gives the words and the figures; these
// check what is written for each type of part, in what order, and what never leaves the session.
public sealed class SessionTextTests
{
    private static readonly DateTime Now = new(2026, 12, 19, 18, 30, 0);
    private static readonly Dictionary<Guid, Movement> Movements = new[] { "Back squat", "Echo bike", "Wall ball", "Thruster", "Pull-up", "Ring row" }
        .Select(name => Movement.Seeded(name, name == "Back squat", DateTimeOffset.UnixEpoch)).ToDictionary(m => m.Id);

    private static readonly SessionTextWords Words = new(
        Head: part => part.GetType().Name.Replace("Part", "", StringComparison.Ordinal).ToUpperInvariant(),
        Score: part => part switch { ForTimePart => "6:48", AmrapPart => "5t + 12", EmomPart => "130 reps", StrengthPart => "Back squat 100 kg", _ => null },
        ScoreLine: score => $"Score : {score}",
        Intervals: part => part is EmomPart emom ? $"{emom.IntervalCount} × {emom.IntervalSeconds} s" : null,
        Headings: part => part.BlockRounds is { } rounds
            ? rounds.Select((count, block) => (At: part.Blocks().Take(block).Sum(b => b.Lines.Count), Title: $"{count} rounds")).ToDictionary(h => h.At, h => h.Title)
            : part.Lines().Count(l => l[0].IsBuyIn) is > 0 and var buyIn ? new() { [0] = "Buy-in", [buyIn] = "Un tour" } : [],
        Rounds: rounds => $"{rounds} rounds",
        Heading: heading => $"{heading} :",
        Line: (_, sets) => (sets.Count == 1 && sets[0].Reps is { } reps ? $"{reps} " : sets.Count > 1 ? $"{string.Join(" · ", sets.Select(s => s.Reps))} " : "") + Movements[sets[0].MovementId].Name,
        LiftName: (_, lift) => Movements[lift].Name,
        Sets: (strength, lift) => strength.SetsOf(lift).Select(s => $"{s.Reps} @ {s.LoadKg:0} kg"),
        InPlaceOf: name => $"(au lieu de {name})",
        Modified: "modifié");

    private static Guid Id(string name) => Movements.Values.Single(m => m.Name == name).Id;

    private static LineFields Line(string movement, string? reps = null, bool buyIn = false, int block = 0, params string[] more) =>
        new(Id(movement), reps, [], BuyIn: buyIn, Block: block, MoreSets: [.. more.Select(r => new LineSetFields(r))]);

    private static Session Done(string? notes, int? rpe, params PartFields[] parts)
    {
        var (value, errors) = SessionInput.Validate(Now, notes, parts, Now);
        Assert.Empty(errors);
        foreach (var line in value!.Parts.SelectMany(p => p.Movements))
        {
            typeof(PartMovement).GetProperty(nameof(PartMovement.Movement))!.SetValue(line, Movements[line.MovementId]);
        }

        return Session.Create(value with { Rpe = rpe }, DateTimeOffset.UnixEpoch);
    }

    private static string Write(Session session, IReadOnlyList<PrescriptionDifference>? differences = null) =>
        SessionText.Write("Sam. 19 déc. 2026 · Titre", session, _ => differences, Words);

    private static string Of(PartFields part) => Write(Done(null, null, part))["Sam. 19 déc. 2026 · Titre\n\n".Length..];

    private static PartFields Amrap(string? description, params LineFields[] lines) =>
        new(PartType.Amrap, description, "12", "0", "5", "12", Movements: lines);

    private static PartFields ForTime(params LineFields[] lines) =>
        new(PartType.ForTime, null, CapMinutes: "15", Outcome: ForTimeOutcome.Finished, TimeMinutes: "6", TimeSeconds: "48", Movements: lines);

    [Fact]
    public void An_amrap_says_its_score_its_buy_in_and_its_round()
    {
        Assert.Equal(
            "AMRAP\nScore : 5t + 12\nBuy-in :\n- Echo bike\nUn tour :\nSans pause\n- 15 Wall ball",
            Of(Amrap("Sans pause", Line("Echo bike", buyIn: true), Line("Wall ball", "15"))));
    }

    [Fact]
    public void A_for_time_in_blocks_says_the_rounds_of_each()
    {
        var part = new PartFields(PartType.ForTime, null, CapMinutes: "15", Outcome: ForTimeOutcome.Finished, TimeMinutes: "6", TimeSeconds: "48",
            Movements: [Line("Thruster", "20"), Line("Pull-up", "10", block: 1)], BlockRounds: ["3", "2"]);

        Assert.Equal("FORTIME\nScore : 6:48\n3 rounds :\n- 20 Thruster\n2 rounds :\n- 10 Pull-up", Of(part));
    }

    [Fact]
    public void Reps_that_go_down_together_are_said_once()
    {
        Assert.Equal("FORTIME\nScore : 6:48\n21-15-9 :\n- Thruster\n- Pull-up", Of(ForTime(Line("Thruster", "21", more: ["15", "9"]), Line("Pull-up", "21", more: ["15", "9"]))));
        // Reps that differ from a line to the other stay on their lines.
        Assert.Equal("FORTIME\nScore : 6:48\n- 21 · 15 · 9 Thruster\n- 9 · 15 · 21 Pull-up", Of(ForTime(Line("Thruster", "21", more: ["15", "9"]), Line("Pull-up", "9", more: ["15", "21"]))));
    }

    [Fact]
    public void An_emom_says_its_intervals_and_its_reps()
    {
        var part = new PartFields(PartType.Emom, null, IntervalSeconds: "90", IntervalCount: "10", TotalReps: "130", Movements: [Line("Echo bike")]);

        Assert.Equal("EMOM\nScore : 130 reps\n10 × 90 s\n- Echo bike", Of(part));
    }

    [Fact]
    public void A_force_part_says_each_lift_with_its_sets_and_no_score_note_or_percentage()
    {
        var part = new PartFields(PartType.Strength, null, CapMinutes: "15", Lifts: [Id("Back squat")],
            Sets: [new("5", "90", Percent: "75"), new("3", "102", Percent: "85")], Note: "Pause en bas");

        Assert.Equal("STRENGTH\nBack squat\n- 5 @ 90 kg\n- 3 @ 102 kg", Of(part));
    }

    [Fact]
    public void A_renfo_done_several_times_says_its_rounds()
    {
        var part = new PartFields(PartType.Accessory, null, Times: "3", Movements: [Line("Ring row", "8")]);

        Assert.Equal("ACCESSORY\n3 rounds :\n- 8 Ring row", Of(part));
    }

    [Fact]
    public void A_free_form_part_is_its_text_and_a_rest_one_line()
    {
        var session = Done(null, null,
            new PartFields(PartType.FreeForm, "Footing au parc\r\npuis étirements."),
            new PartFields(PartType.Rest, null, Rest: "2:00"),
            new PartFields(PartType.FreeForm, "Gainage"));

        Assert.Equal("Sam. 19 déc. 2026 · Titre\n\nFREEFORM\nFooting au parc\npuis étirements.\n\nREST\n\nFREEFORM\nGainage", Write(session));
    }

    [Fact]
    public void A_modified_benchmark_says_so_and_what_replaces_what()
    {
        var session = Done(null, null, ForTime(Line("Thruster", "21"), Line("Ring row", "21")));

        var text = Write(session, [new(PrescriptionChange.Movement, 1, "Pull-up")]);

        Assert.Equal("Sam. 19 déc. 2026 · Titre\n\nFORTIME · modifié\nScore : 6:48\n- 21 Thruster\n- 21 Ring row (au lieu de Pull-up)", text);
    }

    [Fact]
    public void A_session_without_effort_gives_the_same_text_and_notes_and_effort_never_show()
    {
        var part = new PartFields(PartType.FreeForm, "Footing");

        var rated = Write(Done("Genou gauche", 7, part));
        var unrated = Write(Done(null, null, part));

        Assert.Equal(unrated, rated);
        Assert.DoesNotContain("Genou", rated, StringComparison.Ordinal);
    }
}
