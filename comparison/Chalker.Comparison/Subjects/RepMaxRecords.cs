using Chalker.Domain;

namespace Chalker.Comparison.Subjects;

/// <summary>The form of a record, and the record made or corrected from it: <see cref="RepMaxInput"/> and <see cref="RepMaxRecord"/>.</summary>
internal sealed class RepMaxRecords : Subject
{
    private static readonly DateOnly Today = new(2026, 12, 12);
    private static readonly DateTimeOffset Now = new(2026, 12, 12, 21, 30, 0, TimeSpan.Zero);

    protected override IEnumerable<Case> Cases()
    {
        foreach (var load in new[] { "100", "97,5", "97.5", " 102,25 ", "\u00a0 80\t", "0,01", "500", "500,0", null, "", "  ", "abc", "-5", "1e2", "97,5 kg", "0", "0,00", "500,01", "975", "97,125", "0,001", "500,001", "1234567" })
        {
            yield return Of($"A load typed as {(load is null ? "nothing" : $"\"{load}\"")}", 3, load, Today, null);
        }

        foreach (var reps in new int?[] { null, 0, 1, 2, 3, 4, 5, 6, 10 })
        {
            yield return Of($"Reps: {reps?.ToString(System.Globalization.CultureInfo.InvariantCulture) ?? "none"}", reps, "100", Today, null);
        }

        yield return Of("No date", 1, "100", null, null);
        yield return Of("The day before", 1, "100", Today.AddDays(-1), null);
        yield return Of("The day after", 1, "100", Today.AddDays(1), null);
        yield return Of("A note", 1, "100", Today, "  Barre du fond\n");
        yield return Of("A blank note", 1, "100", Today, " \u00a0\t ");
        yield return Of("The longest note", 1, "100", Today, " " + new string('a', RepMaxRecord.NoteMaxLength) + " ");
        yield return Of("A note too long", 1, "100", Today, new string('a', RepMaxRecord.NoteMaxLength + 1));
        yield return Of("Every problem at once", 4, "975", Today.AddDays(1), new string('a', 301));
        yield return Of("Nothing at all", null, null, null, null);
    }

    /// <summary>Entered by hand, saved with a session, added from an offer, then a record corrected with the same form.</summary>
    private static Case Of(string name, int? reps, string? load, DateOnly? performedOn, string? note)
    {
        var record = MadeUp.Record(MadeUp.Lift("Clean"), 5, 60, Today.AddDays(-40));
        var session = MadeUp.Id("A session with a record");
        return new(name, new { reps, load, performedOn, note, today = Today, now = Now, sessionId = session, record }, () =>
        {
            var (value, errors) = RepMaxInput.Validate(reps, load, performedOn, note, Today);
            if (value is null)
            {
                return new { value, errors, created = Array.Empty<RepMaxRecord>(), corrected = (RepMaxRecord?)null };
            }

            RepMaxRecord[] created =
            [
                RepMaxRecord.Create(record.MovementId, value, Now),
                RepMaxRecord.Create(record.MovementId, value, Now, session, celebrate: true),
                RepMaxRecord.Create(record.MovementId, value, Now, session),
            ];
            record.Correct(value, Now);
            return new { value, errors, created, corrected = (RepMaxRecord?)record };
        });
    }
}
