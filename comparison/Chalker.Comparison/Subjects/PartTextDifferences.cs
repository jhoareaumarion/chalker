using System.Globalization;
using System.Reflection;
using Chalker.Domain;
using Chalker.Web.Operations;
using Chalker.Web.Pages.Sessions;
using Microsoft.AspNetCore.Razor.TagHelpers;
using Microsoft.Extensions.Localization;
using Resx = Chalker.Web.Resources;

namespace Chalker.Comparison.Subjects;

/// <summary>How the pages say what a modified part changes: <c>PartText.Words</c> and <c>PartText.MarkedLine</c>.</summary>
internal sealed class PartTextDifferences : Subject
{
    private static readonly PartText Written = new(
        new Keys<Resx.Sessions>(), new ChalkerSettings(new Uri("http://localhost"), null!, null!, TimeZoneInfo.Utc, [], 0),
        MadeUp.Skills, new Keys<Resx.Skills>(), MadeUp.Benchmarks, MadeUp.Movements);

    protected override IEnumerable<Case> Cases()
    {
        foreach (var change in Enum.GetValues<PrescriptionChange>())
        {
            yield return Words($"Words of {change}", new(change, 0, "Thruster", 43m, QuantityUnit.Kg));
            yield return Words($"Words of {change}, without a movement", new(change));
        }

        yield return Words("Words of a quantity that is not a load", new(PrescriptionChange.Quantity, 0, "Run", 400m, QuantityUnit.M));

        var thruster = MadeUp.Line("Thruster", "21", ("kg", "43"));
        var version = new BenchmarkLine("Thruster", [21, 15, 9], new(43, 29), []);
        var runs = new BenchmarkLine("Run", [null, null], null, [(QuantityUnit.M, 400m)]);
        var load = new PrescriptionDifference(PrescriptionChange.Quantity, 0, "Thruster", 43m, QuantityUnit.Kg);

        yield return Marked("Nothing to mark", "21 Thruster – 43 kg", thruster, []);
        yield return Marked("A line removed marks nothing", "21 Thruster – 43 kg", thruster, [new(PrescriptionChange.LineRemoved, 0, "Thruster")]);
        yield return Marked("A field of the part marks nothing", "21 Thruster – 43 kg", thruster, [new(PrescriptionChange.TimeCap, Prescribed: 720)]);
        yield return Marked("A line added", "21 Thruster – 43 kg", thruster, [new(PrescriptionChange.LineAdded, 0, "Thruster")]);
        yield return Marked("Other reps", "21 Thruster – 43 kg", thruster, [new(PrescriptionChange.Reps, 0, "Thruster")], version);
        yield return Marked("Other sets and other reps are said once", "21 Thruster – 43 kg", thruster, [new(PrescriptionChange.Sets, 0, "Thruster", 3m), new(PrescriptionChange.Reps, 0, "Thruster")], version);
        yield return Marked("Other sets of a version without reps", "Run – 400 m", MadeUp.Line("Run", null, ("m", "400")), [new(PrescriptionChange.Sets, 0, "Run", 2m)], runs);
        yield return Marked("Other sets of a line the version has not", "Run – 400 m", MadeUp.Line("Run", null, ("m", "400")), [new(PrescriptionChange.Sets, 0, "Run", 2m)]);
        yield return Marked("Another load", "21 Thruster – 35 kg", MadeUp.Line("Thruster", "21", ("kg", "35")), [load]);
        yield return Marked("A distance with decimals and thousands", "Run – 1 500,5 m", MadeUp.Line("Run", null, ("m", "1500,5")), [new(PrescriptionChange.Quantity, 0, "Run", 2000.25m, QuantityUnit.M)]);
        yield return Marked("A load that the line does not write so", "21 Thruster – 2×35kg", MadeUp.Line("Thruster", "21", ("kg", "35")), [load]);
        yield return Marked("A load left out", "21 Thruster", MadeUp.Line("Thruster", "21"), [load]);
        yield return Marked("A quantity without a value or a unit", "21 Thruster", MadeUp.Line("Thruster", "21"), [new(PrescriptionChange.Quantity, 0, "Thruster")]);
        yield return Marked("Another movement", "21 Wall ball – 9 kg", MadeUp.Line("Wall ball", "21", ("kg", "9")), [new(PrescriptionChange.Movement, 0, "Thruster")]);
        yield return Marked("Another movement and another load, the longest marked first", "Run 3 m – 43 m",
            MadeUp.Line("Run", null, ("m", "43"), ("cm", "3")), [new(PrescriptionChange.Quantity, 0, "Run", 3m, QuantityUnit.Cm), new(PrescriptionChange.Quantity, 0, "Run", 400m, QuantityUnit.M), new(PrescriptionChange.Movement, 0, "Row erg")]);
        yield return Marked("A mark inside another", "43 kg puis 3 kg", MadeUp.Line("Thruster", "21", ("kg", "43"), ("m", "3")),
            [new(PrescriptionChange.Quantity, 0, "Thruster", 9m, QuantityUnit.M), load with { Prescribed = 50m }]);
        yield return Marked("A mark that starts another, the longest first", "400 cal/h puis 400 cal",
            MadeUp.Line("Row erg", null, ("cal", "400"), ("cal/h", "400")),
            [new(PrescriptionChange.Quantity, 0, "Row erg", 500m, QuantityUnit.Cal), new(PrescriptionChange.Quantity, 0, "Row erg", 500m, QuantityUnit.CalPerHour)]);
        // A movement that is not loaded has no name to mark.
        yield return Marked("Another movement that is not loaded", "21 – 43 kg", MadeUp.Line("Unknown movement", "21", ("kg", "43")),
            [new(PrescriptionChange.Movement, 0, "Thruster"), load with { Prescribed = 50m }], loaded: false);
        yield return Marked("The same value twice is marked everywhere and said once", "43 kg et 43 kg", thruster, [load with { Prescribed = 50m }, load with { Prescribed = 50m }]);
        yield return Marked("A mark at both ends", "43 kg – 43 kg", thruster, [load]);
    }

    private static Case Words(string name, PrescriptionDifference difference) =>
        new(name, new { difference }, () => Written.Words(difference));

    private static Case Marked(string name, string line, LineFields fields, PrescriptionDifference[] differences, BenchmarkLine? prescribed = null, bool loaded = true)
    {
        var part = MadeUp.Session(new DateTime(2026, 12, 5, 18, 30, 0), MadeUp.Renfo("1", fields)).Parts[0];
        var sets = part.Lines()[0];
        if (!loaded)
        {
            foreach (var set in sets)
            {
                typeof(PartMovement).GetProperty(nameof(PartMovement.Movement))!.SetValue(set, null);
            }
        }

        return new(name, new { line, sets, differences, prescribed }, () =>
        {
            using var writer = new StringWriter(CultureInfo.InvariantCulture);
            Written.MarkedLine(line, sets, differences, prescribed).WriteTo(writer, NullHtmlEncoder.Default);
            return writer.ToString();
        });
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
