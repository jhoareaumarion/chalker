using System.Text.Json;
using Chalker.Domain;

namespace Chalker.Comparison.Subjects;

/// <summary>The weight form (ADR 0057): <see cref="BodyWeightInput"/>.</summary>
internal sealed class BodyWeightInputs : Subject
{
    private static readonly DateOnly Today = new(2026, 12, 20);

    protected override IEnumerable<Case> Cases()
    {
        string?[] texts =
        [
            null, "", " ", "74,5", "74.5", " 74.5 ", "\u00a074,5\u202f", "74,5\n", "\ufeff74,5", "74", "074", "74,0", "74,", ",5", "74,55", "7", "1000",
            "20", "20,0", "19,9", "300", "300,0", "300,1", "299,9", "-74", "+74", "1e2", "74 5", "74,5 kg", "lourd", "\u0667\u0664",
        ];
        foreach (var text in texts)
        {
            yield return Of($"{JsonSerializer.Serialize(text)} typed", text, Today);
        }

        yield return Of("No day", "70", null);
        yield return Of("Tomorrow", "70", Today.AddDays(1));
        yield return Of("Yesterday", "70", Today.AddDays(-1));
        yield return Of("Neither a weight nor a day", "", null);
        yield return Of("No weight, tomorrow", "", Today.AddDays(1));
    }

    private static Case Of(string name, string? weight, DateOnly? measuredOn) => new(name, new { weight, measuredOn, today = Today }, () =>
    {
        var (value, errors) = BodyWeightInput.Validate(weight, measuredOn, Today);
        return new { read = BodyWeightInput.Read(weight), value, errors };
    });
}
