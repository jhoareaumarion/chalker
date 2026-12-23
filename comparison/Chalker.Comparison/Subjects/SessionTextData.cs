using System.Reflection;
using Chalker.Domain;
using Chalker.Web.Operations;
using Chalker.Web.Pages.Sessions;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Chalker.Comparison.Subjects;

using Amounts = (QuantityUnit Unit, decimal Value, bool Pair)[];

/// <summary>What the subjects on the texts of a session share: its words as the site has them, and lines of every form.</summary>
internal static class SessionTextData
{
    private static readonly ResourceManagerStringLocalizerFactory Resources = new(Options.Create(new LocalizationOptions()), NullLoggerFactory.Instance);

    /// <summary>The texts of the site, by the class that names their file.</summary>
    public static IStringLocalizer<T> Texts<T>() => new StringLocalizer<T>(Resources);

    /// <summary>The words of the site, with its warm-ups or without.</summary>
    public static PartText Words(bool warmups) => new(Texts<Web.Resources.Sessions>(), Settings with { WarmupEnabled = warmups }, MadeUp.Skills, Texts<Web.Resources.Skills>(), MadeUp.Benchmarks, MadeUp.Movements);

    // Only its warm-up setting is read.
    private static readonly ChalkerSettings Settings = new(new("https://chalker.example"), null!, null!, TimeZoneInfo.Utc, [], 0);

    /// <summary>What only the database sets, or what the form of the site refuses.</summary>
    public static void Set(object entity, string property, object? value) => entity.GetType().GetProperty(property)!.DeclaringType!.GetProperty(property)!.SetValue(entity, value);

    /// <summary>One set of a line: its reps, its quantities, whether it is a warm-up.</summary>
    public sealed record Done(int? Reps, Amounts Quantities, bool Warmup = false);

    /// <summary>A session of one part with these lines, whatever its form would refuse: a phone may hold what an older version saved.</summary>
    public static Session With(Session session, string movement, IEnumerable<Done[]> lines, int? intervalSeconds = null)
    {
        var part = session.Parts.Single();
        part.Movements.Clear();
        part.Movements.AddRange(lines.SelectMany((sets, line) => sets.Select((set, at) => Line(MadeUp.Movement(movement), line, at, set, intervalSeconds))));
        return session;
    }

    private static PartMovement Line(Movement movement, int line, int at, Done set, int? intervalSeconds)
    {
        var made = (PartMovement)Activator.CreateInstance(typeof(PartMovement), BindingFlags.Instance | BindingFlags.NonPublic, null,
            [line, at, movement.Id, set.Reps, set.Quantities, null, set.Warmup, false, intervalSeconds, 0], null)!;
        Set(made, nameof(PartMovement.Movement), movement);
        return made;
    }

    private static (QuantityUnit, decimal, bool) Kg(decimal value, bool pair = false) => (QuantityUnit.Kg, value, pair);

    /// <summary>One set, with every kind of quantity alone and those that go together, and the limits of a time.</summary>
    public static readonly Done[] OneSet =
    [
        new(10, []), new(null, []), new(1, [Kg(62.5m)]), new(10, [Kg(22.5m, true)]), new(null, [Kg(100)]), new(null, [Kg(22.5m, true)]),
        new(10, [(QuantityUnit.Cm, 60, false)]), new(null, [(QuantityUnit.Cm, 50, false)]),
        new(null, [(QuantityUnit.Cal, 15, false)]), new(null, [(QuantityUnit.Cal, 12.5m, false)]), new(null, [(QuantityUnit.Cal, 1, false)]), new(null, [(QuantityUnit.Cal, 0, false)]), new(10, [(QuantityUnit.Cal, 15, false)]),
        new(null, [(QuantityUnit.M, 1000, false)]), new(null, [(QuantityUnit.M, 12345.67m, false)]), new(null, [(QuantityUnit.CalPerHour, 1000, false)]),
        new(null, [(QuantityUnit.Second, 4, false)]), new(null, [(QuantityUnit.Second, 5, false)]), new(null, [(QuantityUnit.Second, 1800, false)]), new(null, [(QuantityUnit.Second, 1801, false)]),
        new(null, [(QuantityUnit.Minute, 2, false)]), new(null, [Kg(10), (QuantityUnit.Minute, 1.5m, false)]),
        new(null, [Kg(10), (QuantityUnit.Second, 45, false)]), new(null, [(QuantityUnit.Second, 45, false), Kg(24, true)]), new(8, [Kg(10), (QuantityUnit.Second, 45, false)]),
        new(null, [(QuantityUnit.Second, 30, false), (QuantityUnit.Cm, 60, false)]), new(null, [(QuantityUnit.Second, 30, false), (QuantityUnit.Minute, 1, false)]),
        new(10, [(QuantityUnit.Cm, 60, false), Kg(20)]), new(null, [(QuantityUnit.M, 400, false), Kg(20, true)]), new(null, [(QuantityUnit.M, 200, false), (QuantityUnit.Cal, 15, false)]),
        new(null, [Kg(10), (QuantityUnit.M, 40, false), (QuantityUnit.Second, 45, false)]), new(null, [Kg(10), (QuantityUnit.Second, 45, false), (QuantityUnit.Minute, 1, false)]),
    ];

    /// <summary>Several sets: alike, not alike, in groups, with a warm-up, with and without reps or quantities.</summary>
    public static readonly Done[][] SeveralSets =
    [
        [new(10, []), new(10, [])], [new(12, []), new(10, []), new(8, [])], [new(12, []), new(12, []), new(8, []), new(12, [])], [new(null, []), new(null, [])], [new(null, []), new(8, [])],
        [new(5, []), new(4, []), new(3, []), new(2, []), new(1, [])],
        // The same load, the most reps last: near the maximum, then beyond it.
        [new(1, [Kg(90)]), new(12, [Kg(90)])],
        [new(10, [Kg(60)]), new(10, [Kg(60)])], [new(10, [Kg(60)]), new(8, [Kg(60)])], [new(10, [Kg(60)]), new(10, [Kg(60)]), new(8, [Kg(62.5m)])], [new(10, [Kg(60)]), new(10, [])], [new(8, [Kg(70)]), new(10, [Kg(70)]), new(12, [Kg(60)])],
        [new(10, [Kg(20)]), new(10, [Kg(20, true)])], [new(10, [Kg(20, true)]), new(10, [Kg(20, true)])], [new(null, [Kg(20)]), new(6, [Kg(20)])], [new(null, [Kg(20)]), new(null, [Kg(24)])],
        [new(10, [Kg(20)], true), new(10, [Kg(60)]), new(10, [Kg(60)])], [new(10, [Kg(60)], true), new(10, [Kg(60)])], [new(10, [], true), new(8, [], true)], [new(null, [(QuantityUnit.M, 400, false)], true)],
        [new(null, [(QuantityUnit.M, 400, false)]), new(null, [(QuantityUnit.M, 400, false)])], [new(null, [(QuantityUnit.M, 400, false)]), new(null, [(QuantityUnit.M, 200, false)])], [new(null, [(QuantityUnit.Cal, 15, false)]), new(null, [(QuantityUnit.M, 200, false)])],
        [new(null, [(QuantityUnit.Second, 45, false)]), new(null, [(QuantityUnit.Second, 30, false)])], [new(null, [Kg(10), (QuantityUnit.Second, 45, false)]), new(null, [Kg(12.5m), (QuantityUnit.Second, 30, false)])],
        [new(10, [Kg(20), (QuantityUnit.Cm, 60, false)]), new(8, [(QuantityUnit.M, 40, false), Kg(20), (QuantityUnit.Cm, 60, false)])],
    ];
}
