using System.Globalization;
using Chalker.Domain;
using Chalker.Web.Pages.Sessions;
using static Chalker.Comparison.MadeUp;

namespace Chalker.Comparison.Subjects;

/// <summary>
/// « Enregistrer » on a new session: what the page of the site does with its forms, in its order, up to the session and
/// the records it adds. Left out: the movements the catalogue lacks, which the page adds in its database.
/// </summary>
internal sealed class NewSessions : Subject
{
    /// <summary>The time it is on the phone.</summary>
    private static readonly DateTime Now = new(2026, 12, 14, 19, 0, 0);

    private static readonly DateTimeOffset Instant = new(2026, 12, 14, 18, 0, 0, TimeSpan.Zero);

    private static readonly MovementChoices Choices = new(AllMovements, Movements);

    private static readonly HashSet<Guid> Lifts = [.. AllMovements.Where(m => m.IsLift).Select(m => m.Id)];

    protected override IEnumerable<Case> Cases()
    {
        RepMaxRecord[] records =
        [
            Record(Lift("Back squat"), 5, 90, new(2026, 11, 1)),
            Record(Lift("Back squat"), 3, 105, new(2026, 11, 1)),
            Record(Lift("Deadlift"), 5, 200, new(2026, 11, 1)),
        ];
        foreach (var (name, session) in Sessions().Concat(SessionForms.MoreSessions()))
        {
            var parts = session.Parts.OrderBy(p => p.Position).ToList();
            yield return Of($"Done: {name}", Now.AddHours(-1), 7, () => [.. parts.Select(PartForm.From)], records);
            yield return Of($"To come: {name}", Now.AddDays(1), 7, () => [.. parts.Select(PartForm.From)], records);
        }

        PartForm Squat(string? load) => new() { Type = "strength", Lifts = [Lift("Back squat").Id.ToString()], ForceCapMin = "20", Sets = [new() { Reps = "3", Load = load }] };
        foreach (var load in new[] { "107,5", "107.5", "105", "105,01", "1050", "107,555", "", "abc" })
        {
            yield return Of($"A load typed {load}|", Now, null, () => [Squat(load)], records);
        }

        foreach (var value in new[] { "52,5", "52.5", "52,555", "0", "", null })
        {
            yield return Of($"A quantity typed {value ?? "null"}|", Now, null, () => [Amrap("4", Line("Thruster", "10", new() { Unit = "kg", Value = value }))]);
        }

        yield return Of("The quantity a line lacks is the choice of the athlete", Now, null, () => [Amrap("4", Line("Box jump", "10"), Line("KB swing", "10"), Line("Pull-up", "10"), Line("Row erg", "10"))]);
        yield return Of("A line without a movement of the catalogue", Now, null, () => [Amrap("4", (Guid.Empty.ToString(), "10", null), Line("Pull-up", "10"))]);
        yield return Of("Notes", Now, 10, () => [Amrap("4", Line("Pull-up", "10"))], notes: "  Bonnes sensations\n");
        yield return Of("Notes too long", Now, null, () => [Amrap("4", Line("Pull-up", "10"))], notes: new string('a', 2001));
        yield return Of("In a minute", Now.AddMinutes(1), 5, () => [Amrap(null, Line("Pull-up", "10"))]);
        yield return Of("In a minute, with a score", Now.AddMinutes(1), 5, () => [Amrap("4", Line("Pull-up", "10"))]);
        yield return Of("Without a score", Now, null, () => [Amrap(null, Line("Pull-up", "10"))]);
        yield return Of("No part", Now, null, () => []);
        yield return Of("A rest alone", Now, null, () => [new() { Type = "rest", Rest = "2:00" }]);
        yield return Of("Eleven parts", Now, null, () => [.. Enumerable.Range(0, 11).Select(_ => Amrap("4", Line("Pull-up", "10")))]);
        yield return Of("Two parts, each with its error", Now, null, () => [Amrap("x", Line("Pull-up", "0")), new() { Type = "free_form", Description = " " }]);
    }

    private static (string, string?, QuantityForm?) Line(string movement, string? reps, QuantityForm? quantity = null) => (Movement(movement).Id.ToString(), reps, quantity);

    private static PartForm Amrap(string? rounds, params (string Movement, string? Reps, QuantityForm? Quantity)[] lines)
    {
        var part = new PartForm
        {
            Type = "amrap",
            DurationMin = "12",
            Rounds = rounds,
            ExtraReps = null,
            Movements = [.. lines.Select(l => l.Movement)],
            Reps = [.. lines.Select(l => l.Reps)],
        };
        foreach (var (i, line) in lines.Index())
        {
            if (line.Quantity is { } quantity)
            {
                quantity.Line = i;
                part.Qty.Add(quantity);
            }
        }

        return part;
    }

    private static Case Of(string name, DateTime performed, int? rpe, Func<List<PartForm>> parts, RepMaxRecord[]? records = null, string? notes = null)
    {
        records ??= [];
        var athlete = Athlete.FirstSignIn("https://login.example", "made-up", "Made up", Created);
        athlete.ChooseDefaults(50, 15, 16);
        var input = new
        {
            performed = performed.ToString("yyyy-MM-dd'T'HH:mm", CultureInfo.InvariantCulture),
            notes,
            rpe,
            parts = parts().Select(SessionForms.Shown),
            records,
            defaults = new { athlete.DefaultBoxCm, athlete.DefaultDumbbellKg, athlete.DefaultKettlebellKg },
            now = Instant,
            localNow = Now.ToString("yyyy-MM-dd'T'HH:mm:ss", CultureInfo.InvariantCulture),
        };
        return new(name, input, () =>
        {
            var forms = parts();
            foreach (var form in forms)
            {
                form.ShareUnits();
                form.OneQuantityPerLine(Choices, athlete.DefaultFor);
            }

            var (value, errors) = SessionInput.Validate(performed, notes, [.. forms.Select(f => f.ToFields(Choices))], Now, planned: false, canPlan: true, Benchmarks);
            if (value is null)
            {
                return new { recorded = (object?)null, errors };
            }

            var session = Domain.Session.Create(value with { Rpe = rpe }, Instant);
            var (removed, added) = Domain.AutomaticPrs.Apply(session, records, Instant, Lifts);
            return new { recorded = new { movements = Array.Empty<Movement>(), session, removed, added }, errors };
        });
    }
}
