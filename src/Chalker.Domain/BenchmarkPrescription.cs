namespace Chalker.Domain;

/// <summary>What a <see cref="PrescriptionDifference"/> is about.</summary>
public enum PrescriptionChange
{
    /// <summary>An AMRAP's duration, in seconds.</summary>
    Duration,

    /// <summary>A For Time's time cap, in seconds.</summary>
    TimeCap,

    /// <summary>An EMOM's interval, in seconds.</summary>
    IntervalSeconds,

    /// <summary>An EMOM's number of intervals.</summary>
    IntervalCount,

    /// <summary>How many times the part was done.</summary>
    Times,

    /// <summary>A line's movement was replaced.</summary>
    Movement,

    /// <summary>A line has another number of sets.</summary>
    Sets,

    /// <summary>A line has other reps in at least one set.</summary>
    Reps,

    /// <summary>A line has another value of a quantity the version prescribes.</summary>
    Quantity,

    /// <summary>The part has a line the version does not.</summary>
    LineAdded,

    /// <summary>The part lacks a line the version has.</summary>
    LineRemoved,
}

/// <summary>
/// One field of a part that is not what its benchmark version prescribes (ADR 0047). <see cref="Line"/> is the index of
/// the movement line (of the part for <see cref="PrescriptionChange.LineAdded"/>, else of the version, which is the
/// same line), -1 for a field of the part. <see cref="Movement"/> is the version's movement of the line (the part's for
/// an added one). <see cref="Prescribed"/> is the version's value, null when there is none to tell (a movement, a line).
/// <see cref="Unit"/> goes with a <see cref="PrescriptionChange.Quantity"/>.
/// </summary>
public sealed record PrescriptionDifference(PrescriptionChange Change, int Line = -1, string? Movement = null, decimal? Prescribed = null, QuantityUnit? Unit = null);

/// <summary>The comparison of an attempt with the prescription of its benchmark version (ADR 0047), derived on each view, never stored.</summary>
public static class BenchmarkPrescription
{
    /// <summary>
    /// What <paramref name="part"/> changes against <paramref name="version"/>, empty when it is done as prescribed: the
    /// type's parameters, the times, and line by line the movement (by name), the number of sets, each set's reps and
    /// the quantities the version prescribes. The description is not compared, nor a quantity the version leaves out.
    /// Lines are compared by position, as the form fills them (<c>PartForm.ForBenchmark</c>). A load is the version's for
    /// the column <paramref name="loads"/> names; while it is null, loads are not compared. The movements of the part's
    /// lines must be loaded.
    /// </summary>
    public static IReadOnlyList<PrescriptionDifference> Differences(SessionPart part, BenchmarkVersion version, BenchmarkLoads? loads)
    {
        var found = new List<PrescriptionDifference>();
        switch (part)
        {
            case AmrapPart amrap when version.DurationSeconds is { } duration && amrap.DurationSeconds != duration:
                found.Add(new(PrescriptionChange.Duration, Prescribed: duration));
                break;
            case ForTimePart forTime when forTime.TimeCapSeconds != version.TimeCapSeconds:
                found.Add(new(PrescriptionChange.TimeCap, Prescribed: version.TimeCapSeconds));
                break;
            case EmomPart emom:
                if (version.IntervalSeconds is { } seconds && emom.IntervalSeconds != seconds)
                {
                    found.Add(new(PrescriptionChange.IntervalSeconds, Prescribed: seconds));
                }

                if (version.IntervalCount is { } count && emom.IntervalCount != count)
                {
                    found.Add(new(PrescriptionChange.IntervalCount, Prescribed: count));
                }

                break;
        }

        if (part.Times != 1)
        {
            found.Add(new(PrescriptionChange.Times, Prescribed: 1));
        }

        var lines = part.Lines();
        for (var i = 0; i < Math.Max(lines.Count, version.Lines.Count); i++)
        {
            if (i >= version.Lines.Count)
            {
                found.Add(new(PrescriptionChange.LineAdded, i, lines[i][0].Movement?.Name));
            }
            else if (i >= lines.Count)
            {
                found.Add(new(PrescriptionChange.LineRemoved, i, version.Lines[i].Movement));
            }
            else
            {
                Compare(i, lines[i], version.Lines[i], loads, found);
            }
        }

        return found;
    }

    private static void Compare(int index, IReadOnlyList<PartMovement> sets, BenchmarkLine line, BenchmarkLoads? loads, List<PrescriptionDifference> found)
    {
        if (sets[0].Movement?.Name != line.Movement)
        {
            found.Add(new(PrescriptionChange.Movement, index, line.Movement));
        }

        if (sets.Count != line.Sets)
        {
            found.Add(new(PrescriptionChange.Sets, index, line.Movement, line.Sets));
        }
        else if (sets.Select(s => (int?)s.Reps).SequenceEqual(line.Reps) is false)
        {
            found.Add(new(PrescriptionChange.Reps, index, line.Movement));
        }

        // The quantities the version prescribes: its load for the athlete's column, else its own. A set that lacks one
        // or has another value changes the line, once per unit.
        var prescribed = line.Load is { } load
            ? loads is { } chosen ? [(QuantityUnit.Kg, load.For(chosen))] : []
            : line.Quantities;
        foreach (var (unit, value) in prescribed)
        {
            if (sets.Any(s => s.Quantities.FirstOrDefault(q => q.Unit == unit)?.Value != value))
            {
                found.Add(new(PrescriptionChange.Quantity, index, line.Movement, value, unit));
            }
        }
    }
}
