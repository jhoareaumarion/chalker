namespace Chalker.Domain;

/// <summary>
/// The words and figures of <see cref="SessionText"/>, as the app writes them on a session's page; their French comes
/// from the app's resources.
/// </summary>
/// <param name="Head">The head of a part, its type in capitals: "FOR TIME · cap 15′", "FRAN · Rx".</param>
/// <param name="Score">The score of a part, "5t + 12"; null without one.</param>
/// <param name="ScoreLine">"Score : 5t + 12".</param>
/// <param name="Intervals">How an EMOM is cut, "10 × 90 s"; null when its page does not say it.</param>
/// <param name="Headings">The headings of the groups of lines of a part, by the index of their first line.</param>
/// <param name="Rounds">"3 rounds".</param>
/// <param name="Heading">"3 rounds :".</param>
/// <param name="Line">A movement line, "15 Wall ball – 9 kg".</param>
/// <param name="LiftName">The name of a lift of a Force part.</param>
/// <param name="Sets">The set groups of a lift, "4 × 5 @ 90 kg".</param>
/// <param name="InPlaceOf">"(au lieu de Pull-up)".</param>
/// <param name="Modified">"modifié".</param>
public sealed record SessionTextWords(
    Func<SessionPart, string> Head,
    Func<SessionPart, string?> Score,
    Func<string, string> ScoreLine,
    Func<SessionPart, string?> Intervals,
    Func<SessionPart, IReadOnlyDictionary<int, string>> Headings,
    Func<int, string> Rounds,
    Func<string, string> Heading,
    Func<SessionPart, IReadOnlyList<PartMovement>, string> Line,
    Func<StrengthPart, Guid, string> LiftName,
    Func<StrengthPart, Guid, IEnumerable<string>> Sets,
    Func<string, string> InPlaceOf,
    string Modified);

/// <summary>
/// A session as plain text, to paste in a message (#1000): a first line, then each part with its score, its rounds and
/// its lines. It reads nothing else of the session: no rating, note, place, watch data, 1RM, percentage or record.
/// </summary>
public static class SessionText
{
    /// <param name="title">The first line: the date and the title of the session's page.</param>
    /// <param name="differences">What a part changes against its benchmark version; null for any other part.</param>
    public static string Write(string title, Session session, Func<SessionPart, IReadOnlyList<PrescriptionDifference>?> differences, SessionTextWords words) =>
        string.Join("\n\n", session.Parts.OrderBy(p => p.Position).Select(p => Part(p, differences(p) ?? [], words)).Prepend([title]).Select(block => string.Join('\n', block)));

    private static List<string> Part(SessionPart part, IReadOnlyList<PrescriptionDifference> differences, SessionTextWords words)
    {
        List<string> text = [differences.Count > 0 ? $"{words.Head(part)} · {words.Modified}" : words.Head(part)];
        // The score of a Force part is among its sets.
        if (part is not StrengthPart && words.Score(part) is { } score)
        {
            text.Add(words.ScoreLine(score));
        }

        if (words.Intervals(part) is { } intervals)
        {
            text.Add(intervals);
        }

        if (part is StrengthPart strength)
        {
            foreach (var lift in strength.LiftIds())
            {
                text.Add(words.LiftName(strength, lift));
                text.AddRange(words.Sets(strength, lift).Select(set => $"- {set}"));
            }

            return text;
        }

        var description = (part.Description ?? "").Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var lines = part.Lines().Where(sets => sets[0].Movement is not null).ToList();
        // A Renfo done several times without blocks says its rounds as blocks do.
        if (part is AccessoryPart { BlockRounds: null, Times: > 1 })
        {
            text.Add(words.Heading(words.Rounds(part.Times)));
        }

        var ladder = Ladder(part, lines);
        if (ladder is not null)
        {
            text.Add(words.Heading(ladder));
        }

        var headings = words.Headings(part);
        var blocks = part.BlockRounds is not null;
        if (headings.Count == 0 || blocks)
        {
            text.AddRange(description);
        }

        for (var at = 0; at < lines.Count; at++)
        {
            if (headings.TryGetValue(at, out var heading))
            {
                text.Add(words.Heading(heading));
                // After a buy-in, the text of the part is that of its rounds.
                if (at > 0 && !blocks)
                {
                    text.AddRange(description);
                }
            }

            var sets = lines[at];
            var line = ladder is null ? words.Line(part, sets) : WithoutReps(words.Line(part, [sets[0]]), sets[0].Reps!.Value);
            foreach (var other in differences.Where(d => d.Line == at && d is { Change: PrescriptionChange.Movement, Movement: not null }))
            {
                line = $"{line} {words.InPlaceOf(other.Movement!)}";
            }

            text.Add($"- {line}");
        }

        return text;
    }

    /// <summary>
    /// "21-15-9", when every line of a For Time goes through the same changing reps with its own quantities unchanged:
    /// said once above the lines. Null otherwise.
    /// </summary>
    private static string? Ladder(SessionPart part, List<IReadOnlyList<PartMovement>> lines)
    {
        if (part is not ForTimePart { BlockRounds: null } || lines.Count == 0 || lines.Any(sets => sets[0].IsBuyIn))
        {
            return null;
        }

        var reps = lines[0].Select(s => s.Reps).ToList();
        if (reps.Count < 2 || reps.Contains(null) || reps.Distinct().Count() < 2)
        {
            return null;
        }

        static IEnumerable<(QuantityUnit, decimal, bool)> Quantities(PartMovement set) => set.OrderedQuantities().Select(q => (q.Unit, q.Value, q.Pair));
        return lines.All(sets => sets.Select(s => s.Reps).SequenceEqual(reps) && sets.All(s => Quantities(s).SequenceEqual(Quantities(sets[0]))))
            ? string.Join('-', reps)
            : null;
    }

    private static string WithoutReps(string line, short reps) =>
        line.StartsWith(FormattableString.Invariant($"{reps} "), StringComparison.Ordinal) ? line[(line.IndexOf(' ', StringComparison.Ordinal) + 1)..] : line;
}
