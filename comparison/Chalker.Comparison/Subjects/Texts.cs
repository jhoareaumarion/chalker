using System.Globalization;
using Chalker.Domain;

namespace Chalker.Comparison.Subjects;

/// <summary>What C# does with a text and JavaScript does otherwise: the spaces it trims, its lower case, its orders.</summary>
internal sealed class Texts : Subject
{
    protected override IEnumerable<Case> Cases()
    {
        // Every space of Unicode, and what looks like one: U+0085 is a space in C# only, U+FEFF in JavaScript only.
        int[] spaces = [0, 9, 10, 11, 12, 13, 0x1C, 0x1F, 0x20, 0x85, 0xA0, 0x1680, 0x180E, .. Enumerable.Range(0x2000, 16), 0x2028, 0x2029, 0x202F, 0x205F, 0x2060, 0x3000, 0xFEFF];
        foreach (var space in spaces)
        {
            var text = $"{(char)space}a{(char)space}b{(char)space}";
            yield return new($"Trim U+{space:X4}", new { text }, () => new { trimmed = text.Trim(), key = Movement.KeyOf(text) });
        }

        yield return new("Nothing but spaces", new { text = " \t\u00a0\n" }, () => new { trimmed = "", key = Movement.KeyOf(" \t\u00a0\n") });

        // Latin, Greek, Cyrillic and Armenian, then their extensions, whatever a phone types.
        foreach (var (from, to) in new[] { (0x41, 0x5A), (0xC0, 0x24F), (0x370, 0x58F), (0x1E00, 0x1FFF), (0x2100, 0x218F), (0xFF21, 0xFF3A), (0x10400, 0x10427) })
        {
            var text = string.Concat(Enumerable.Range(from, to - from + 1).Where(c => CharUnicodeInfo.GetUnicodeCategory(c) is not UnicodeCategory.OtherNotAssigned).Select(char.ConvertFromUtf32));
            yield return new($"Lower case from U+{from:X4}", new { text }, () => new { trimmed = text.Trim(), key = Movement.KeyOf(text) });
        }

        yield return new("A capital sigma at the end of a word", new { text = "ΟΔΟΣ ΟΔΟΣ" }, () => new { trimmed = "ΟΔΟΣ ΟΔΟΣ", key = Movement.KeyOf("ΟΔΟΣ ΟΔΟΣ") });

        string[] words = [.. MadeUp.AllMovements.Select(m => m.Name), "épaulé", "Epaulé", "epaule", "Épaulé", "pull up", "Pull-Up", "pullup", "Œuf", "oeuf", "zèbre", "Zebre", "10 km", "9 km", "", "a_b", "a b", "a-b", "a’b", "a'b"];
        yield return new("Words in both orders", new { texts = words }, () => new
        {
            ordinal = words.Order(StringComparer.Ordinal),
            french = words.Order(StringComparer.CurrentCulture),
        });
        var ids = Enumerable.Range(0, 60).Select(i => MadeUp.Id($"Id {i}")).ToList();
        yield return new("Ids", new { texts = ids }, () => new { ordinal = ids.Order(), french = (string[]?)null });
    }
}
