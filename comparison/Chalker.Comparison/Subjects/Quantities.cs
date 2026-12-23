using Chalker.Domain;

namespace Chalker.Comparison.Subjects;

/// <summary>A quantity and a load as typed: <see cref="Quantity"/> and <see cref="Kilograms"/>.</summary>
internal sealed class Quantities : Subject
{
    protected override IEnumerable<Case> Cases()
    {
        string[] texts =
        [
            "", " ", "0", "0,00", "0,004", "0,01", "5", "05", "000005", "0000005", "12.5", "12,5", "12,50", "12,500", "12,505", "12,", ",5", "-5", "+5", "1e2", "1,2,3", "12.5,", "5 kg",
            "199,99", "200", "200,01", "499,99", "500", "500,00", "500,001", "500,01", "99999,99", "99999,999", "100000", "999999", "1000000", "0,123456", "0,1234567",
            "1 000", "1\u00a0000", "1\u202f000", "1\u2009000", " 5 ", "5\t", "1 0 0,5",
        ];
        foreach (var text in texts)
        {
            yield return new($"\"{text}\"", new { text }, () => new
            {
                quantities = Quantity.Units.Select(u =>
                {
                    var (value, problem) = Quantity.Parse(text, u.Unit);
                    return new { value, problem };
                }),
                load = Load(text, false),
                loadOrZero = Load(text, true),
            });
        }

        string?[] codes = [null, "", "kg", "KG", "cal", "cal/h", "calPerHour", "m", "cm", "s", "min", "minute"];
        yield return new("The codes of the units", new { codes }, () => new
        {
            units = codes.Select(Quantity.FromCode),
            all = Enum.GetValues<QuantityUnit>().Select(u => new { unit = u, code = Quantity.Code(u), max = Quantity.Max(u) }),
        });
        yield return new("The standard values", new { kinds = Enum.GetValues<StandardKind>() }, () => Enum.GetValues<StandardKind>().Select(Standards.Values));
        string[]?[] implements = [null, [], ["box"], ["dumbbell"], ["kettlebell"], ["dumbbell", "box"], ["kettlebell", "box"], ["barbell"]];
        QuantityUnit?[] units = [null, .. Enum.GetValues<QuantityUnit>()];
        yield return new("The standard list of a quantity", new { implements, units }, () => implements.Select(i => units.Select(u => Standards.For(i, u))));
    }

    private static object Load(string text, bool allowZero)
    {
        var (value, problem) = Kilograms.Parse(text, allowZero);
        return new { value, problem };
    }
}
