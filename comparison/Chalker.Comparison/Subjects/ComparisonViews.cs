using System.Globalization;
using System.Text.Encodings.Web;
using Chalker.Domain;
using Chalker.Web.Operations;
using Chalker.Web.Pages.Sessions;
using Microsoft.AspNetCore.Html;
using Microsoft.AspNetCore.Razor.TagHelpers;
using Microsoft.Extensions.Localization;
using Resx = Chalker.Web.Resources;

namespace Chalker.Comparison.Subjects;

/// <summary>
/// The « Comparaison » card of an attempt's page: <c>ComparisonView</c>. Each text of the site is written as its key with
/// its values, "Cmp.Verdict.First(…)", which the app gives back from what its rule returns.
/// </summary>
internal sealed class ComparisonViews : Subject
{
    private static readonly PartText Written = new(
        new Keys<Resx.Sessions>(), new ChalkerSettings(new Uri("http://localhost"), null!, null!, TimeZoneInfo.Utc, [], 0),
        MadeUp.Skills, new Keys<Resx.Skills>(), MadeUp.Benchmarks, MadeUp.Movements);

    protected override IEnumerable<Case> Cases()
    {
        yield return Of("A first attempt", [On("2026-12-01", Fran(300))]);
        yield return Of("A first attempt after other versions, the latest of which is told",
            [On("2026-11-20", Fran(200), BenchmarkLevel.Beginner), On("2026-11-01", Fran(210), BenchmarkLevel.Scaled), On("2026-12-01", Fran(300))]);
        yield return Of("A first attempt after another benchmark in another version",
            [On("2026-11-01", Fran(200), BenchmarkLevel.Scaled, "grace"), On("2026-12-01", Fran(300))]);
        yield return Of("A new best over a modified best", [On("2026-11-20", Fran(288, "35")), On("2026-12-10", Fran(271))]);
        yield return Of("An AMRAP without a round of counted reps",
            [On("2026-11-26", MadeUp.Amrap("20", "0", "30", MadeUp.Line("Burpee", null)), key: "cindy"), On("2026-12-11", MadeUp.Amrap("20", "0", "41", MadeUp.Line("Burpee", null)), key: "cindy")]);
        yield return Of("A first attempt that is modified", [On("2026-12-01", Fran(300, "35"))]);
        yield return Of("A new best, the previous one modified", [On("2026-10-20", Fran(288)), On("2026-12-03", Fran(295, "35")), On("2026-12-10", Fran(271))]);
        yield return Of("A new best within normal variation of the best", [On("2026-10-20", Fran(280)), On("2026-12-03", Fran(330)), On("2026-12-10", Fran(271))]);
        yield return Of("A new best within normal variation of the previous only", [On("2026-10-20", Fran(400)), On("2026-11-20", Fran(410)), On("2026-12-10", Fran(398))]);
        yield return Of("Worse, within normal variation", [On("2026-11-19", Fran(262)), On("2026-12-03", Fran(270))]);
        yield return Of("Worse, the best is modified", [On("2026-10-20", Fran(200, "35")), On("2026-11-20", Fran(262)), On("2026-12-03", Fran(300))]);
        yield return Of("Better than the previous, the best stays", [On("2026-10-20", Fran(200)), On("2026-11-20", Fran(400)), On("2026-12-03", Fran(300))]);
        yield return Of("Equal times", [On("2026-11-20", Fran(300)), On("2026-12-03", Fran(300))]);
        yield return Of("A second more", [On("2026-11-20", Fran(300)), On("2026-12-03", Fran(301))]);
        yield return Of("A second less", [On("2026-11-20", Fran(300)), On("2026-12-03", Fran(299))]);
        yield return Of("An earlier year", [On("2025-12-31", Fran(300)), On("2026-01-01", Fran(280))]);
        yield return Of("A later attempt is not on the card", [On("2026-10-01", Fran(300)), On("2026-11-01", Fran(280)), On("2026-12-01", Fran(200))], 1);

        yield return Of("A finished time after a cap", [On("2026-11-12", Missing(72)), On("2026-12-10", Fran(700))]);
        yield return Of("A cap after a finished time", [On("2026-11-12", Fran(700)), On("2026-12-10", Missing(1))]);
        yield return Of("A cap after a cap, the best finished", [On("2026-09-02", Fran(690)), On("2026-11-20", Missing(20)), On("2026-12-17", Missing(15))]);
        yield return Of("A rep missing less", [On("2026-11-20", Missing(16)), On("2026-12-17", Missing(15))]);
        yield return Of("A rep missing more", [On("2026-11-20", Missing(14)), On("2026-12-17", Missing(15))]);
        yield return Of("Reps missing after reps done", [On("2026-11-01", Done(60)), On("2026-11-12", Missing(20))]);
        yield return Of("Reps done after reps missing", [On("2026-11-01", Missing(20)), On("2026-11-12", Done(1))]);
        yield return Of("A rep done more", [On("2026-11-01", Done(60)), On("2026-11-12", Done(61))]);
        yield return Of("A rep done less", [On("2026-11-01", Done(61)), On("2026-11-12", Done(60))]);

        yield return Of("An AMRAP", [On("2026-11-26", Cindy(17, 22), key: "cindy"), On("2026-12-11", Cindy(18, 7), key: "cindy")]);
        yield return Of("An AMRAP, first", [On("2026-12-11", Cindy(18, 7), key: "cindy")]);
        yield return Of("An AMRAP of one rep", [On("2026-12-11", Cindy(0, 1), key: "cindy")]);
        yield return Of("An AMRAP of one rep more", [On("2026-11-26", Cindy(17, 3), key: "cindy"), On("2026-12-11", Cindy(17, 4), key: "cindy")]);
        yield return Of("An AMRAP with more rounds of a lighter round, the same total", [On("2026-11-26", Cindy(2, 0), key: "cindy"), On("2026-12-11", Cindy(3, 0, "5", "5", "10"), key: "cindy")]);
        yield return Of("An EMOM of one rep less", [On("2026-12-01", Emom(850), key: "chelsea"), On("2026-12-17", Emom(849), key: "chelsea")]);

        // Every change a line can have, on the previous attempt and on the best.
        var asked = Fran(280);
        var thruster = asked.Movements![0];
        var pullUp = asked.Movements[1];
        foreach (var (name, lines) in new (string, LineFields[])[]
        {
            ("another movement", [thruster, pullUp with { MovementId = MadeUp.Movement("Ring row").Id }]),
            ("a set more", [thruster, pullUp with { MoreSets = [.. pullUp.MoreSets!, MadeUp.Set("3")] }]),
            ("other reps", [thruster, pullUp with { Reps = "20" }]),
            ("no load", [MadeUp.Line("Thruster", "21") with { MoreSets = [MadeUp.Set("15"), MadeUp.Set("9")] }, pullUp]),
            ("a load on a later set only changed", [thruster with { MoreSets = [MadeUp.Set("15", ("kg", "43")), MadeUp.Set("9", ("kg", "45"))] }, pullUp]),
            ("a line more", [thruster, pullUp, MadeUp.Line("Burpee", "5")]),
            ("a line less", [thruster]),
            ("everything", [MadeUp.Line("Wall ball", "20", ("kg", "9")), pullUp with { Reps = "1" }, MadeUp.Line("Burpee", "5")]),
        })
        {
            yield return Of($"Changes of a previous attempt: {name}", [On("2026-10-20", asked with { Movements = lines }), On("2026-12-03", Fran(300))]);
        }

        yield return Of("The other column is chosen", [On("2026-10-20", Fran(280)), On("2026-12-03", Fran(300))], loads: Sex.Women);
        yield return Of("No column is chosen", [On("2026-10-20", Fran(280, "35")), On("2026-12-03", Fran(300))], loads: null);
        yield return Of("A version with runs, modified", [On("2026-10-20", Helen("300"), key: "helen"), On("2026-12-03", Helen("400"), key: "helen")]);

        // No valid score counts 0, so no difference lacks a percentage: one is made up.
        yield return Of("A difference without a percentage", [On("2026-10-20", Fran(280)), On("2026-12-03", Fran(300))],
            vsPrevious: new(1, 5, null, DifferenceUnit.Reps, CappedSide.None, false));
    }

    private static Case Of(string name, BenchmarkComparison.Attempt[] attempts, int? index = null, Sex? loads = Sex.Men, BenchmarkComparison.Difference? vsPrevious = null)
    {
        var of = index ?? attempts.Length - 1;
        var lines = attempts.Select(a => a.Part.Lines().Select(sets => Written.Line(a.Part, sets))).ToList();
        var scores = attempts.Select(a => Written.Score(a.Part)).ToList();
        return new(name, new { attempts, of, loads, lines, scores, vsPrevious }, () =>
        {
            var culture = CultureInfo.CurrentCulture;
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("fr-FR");
            try
            {
                var result = BenchmarkComparison.Of(attempts[of], attempts);
                if (vsPrevious is not null)
                {
                    result = result with { VsPrevious = vsPrevious };
                }

                var benchmark = MadeUp.Benchmarks.Find(attempts[of].Key)!;
                var view = ComparisonView.Of(result, attempts, benchmark, loads, Written, new Keys<Resx.Sessions>(), Guid.Empty);
                return new
                {
                    verdict = view.Verdict,
                    isNewBest = view.IsNewBest,
                    rows = view.Rows.Select(r => new
                    {
                        label = r.Label,
                        value = r.Value,
                        date = r.Date,
                        extra = r.Extra,
                        modified = r.Modified,
                        changes = r.Changes.Select(Html),
                        chip = r.Chip is { } chip ? new { better = chip.Better, text = chip.Text, normal = chip.Normal } : null,
                        gap = r.Gap,
                    }),
                    notes = view.Notes,
                    name = view.Name,
                    partId = view.PartId,
                };
            }
            finally
            {
                CultureInfo.CurrentCulture = culture;
            }
        });
    }

    private static string Html(IHtmlContent content)
    {
        using var writer = new StringWriter(CultureInfo.InvariantCulture);
        content.WriteTo(writer, NullHtmlEncoder.Default);
        return writer.ToString();
    }

    private static PartFields Fran(int seconds, string kg = "43")
    {
        (string, string)[] load = [("kg", kg)];
        return MadeUp.ForTime("12", string.Create(CultureInfo.InvariantCulture, $"{seconds / 60}:{seconds % 60:00}"),
            MadeUp.Line("Thruster", "21", load) with { MoreSets = [MadeUp.Set("15", load), MadeUp.Set("9", load)] },
            MadeUp.Line("Pull-up", "21") with { MoreSets = [MadeUp.Set("15"), MadeUp.Set("9")] });
    }

    private static PartFields Missing(int reps) =>
        Fran(0) with { Outcome = ForTimeOutcome.Capped, RepsMissing = reps.ToString(CultureInfo.InvariantCulture), TimeMinutes = null, TimeSeconds = null };

    private static PartFields Done(int reps) =>
        Missing(1) with { RepsMissing = null, RepsAtCap = reps.ToString(CultureInfo.InvariantCulture) };

    private static PartFields Helen(string metres) =>
        MadeUp.ForTime("14", "11:00",
            MadeUp.Line("Run", null, ("m", metres)) with { MoreSets = [MadeUp.Set(null, ("m", metres)), MadeUp.Set(null, ("m", metres))] },
            MadeUp.Line("Wall ball", "21", ("kg", "24")) with { MoreSets = [MadeUp.Set("21", ("kg", "24")), MadeUp.Set("21", ("kg", "24"))] },
            MadeUp.Line("Pull-up", "12") with { MoreSets = [MadeUp.Set("12"), MadeUp.Set("12")] });

    private static PartFields Emom(int total) => MadeUp.Emom("60", "30", total.ToString(CultureInfo.InvariantCulture), MadeUp.Line("Pull-up", "5"));

    private static PartFields Cindy(int rounds, int extra, params string[] lines)
    {
        string[] movements = ["Pull-up", "Push-up", "Air squat"];
        string[] asked = ["5", "10", "15"];
        var reps = lines.Length > 0 ? lines : asked;
        return MadeUp.Amrap("20", rounds.ToString(CultureInfo.InvariantCulture), extra.ToString(CultureInfo.InvariantCulture), [.. reps.Select((r, i) => MadeUp.Line(movements[i], r))]);
    }

    private static BenchmarkComparison.Attempt On(string day, PartFields fields, BenchmarkLevel level = BenchmarkLevel.Rx, string key = "fran")
    {
        var session = MadeUp.Session(DateTime.Parse($"{day} 18:30", CultureInfo.InvariantCulture), fields);
        if (!session.MarkPart(0, MadeUp.Benchmarks.Find(key), level, MadeUp.Created))
        {
            throw new InvalidOperationException($"The part is not a {key}.");
        }

        return new(session.PerformedOn, session.PerformedAt, session.Parts[0]);
    }

    /// <summary>A text is its key, followed by its values.</summary>
    private sealed class Keys<T> : IStringLocalizer<T>
    {
        public LocalizedString this[string name] => new(name, name);

        public LocalizedString this[string name, params object[] arguments] =>
            new(name, $"{name}({string.Join('|', arguments)})");

        public IEnumerable<LocalizedString> GetAllStrings(bool includeParentCultures) => [];
    }
}
