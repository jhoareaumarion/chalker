using Chalker.Domain;
using Chalker.Web.Data;
using Chalker.Web.Operations;
using Microsoft.AspNetCore.Mvc;

namespace Chalker.Web.Pages.Sessions;

/// <summary>What the pages entered step by step offer: a new « WOD libre » (ADR 0053) and the correction of a session (ADR 0054).</summary>
internal abstract class StepsFormModel(ChalkerDbContext db, Clock clock, MovementCatalogue catalogue, TimeProvider time, DataRequests dataRequests, MovementAliases aliases) : SessionFormModel(db, clock, catalogue, time, dataRequests)
{
    /// <summary>The minutes offered in one tap: they divide by 2 to 5, the number of movements of most WODs.</summary>
    public static readonly IReadOnlyList<int> UsualMinutes = [6, 8, 10, 12, 15, 16, 18, 20, 24, 30];

    /// <summary>The reps or calories offered in one tap, and the metres.</summary>
    public static readonly IReadOnlyList<(string Of, IReadOnlyList<int> Values)> UsualCounts = [("quick", [5, 10, 15, 20, 30]), ("quick-m", [200, 400, 500, 800, 1000])];

    /// <summary>
    /// The durations of a movement offered in one tap, in seconds, and whether a Renfo offers each (#746): it holds for 30, 45,
    /// 60 or 90 s, and the other types for 30 s to 5 minutes. A value is on the page once.
    /// </summary>
    public static readonly IReadOnlyList<(int Seconds, string Renfo)> UsualSeconds = [(30, "all"), (40, "other"), (45, "renfo"), (60, "all"), (90, "all"), (120, "other"), (180, "other"), (240, "other"), (300, "other")];

    /// <summary>The durations of a rest between two parts offered in one tap (#747), in seconds.</summary>
    public static readonly IReadOnlyList<int> UsualRests = [30, 60, 90, 120, 150, 180, 240, 300];

    /// <summary>The weights of a wall ball; today's form takes any.</summary>
    public static readonly IReadOnlyList<decimal> BallKg = [6m, 9m];

    /// <summary>What the script holds of the session, which it posts beside the fields: given back as it came when the session is refused.</summary>
    [BindProperty]
    public string? Steps { get; set; }

    /// <summary>
    /// The 1RM of each lift on the day of the session, today for a new one (ADR 0020), put in the page: the % of a Force set is
    /// worked out in the browser, which may be offline (#745).
    /// </summary>
    private IReadOnlyDictionary<Guid, LiftMaxView> _maxes = new Dictionary<Guid, LiftMaxView>();

    /// <summary>The 1RM of a lift in kg to 0.5 kg, as a number the script reads; empty without one.</summary>
    public string MaxOf(MovementChoice lift) => _maxes.TryGetValue(lift.Id, out var max) ? SetEffortView.Rounded(max.Max.LoadKg).ToString("0.##", System.Globalization.CultureInfo.InvariantCulture) : "";

    /// <summary>The 1RM of the lift is an estimate, from a 3 or 5 rep max or another lift (ADR 0020), marked « ≈ ».</summary>
    public bool IsEstimated(MovementChoice lift) => _maxes.TryGetValue(lift.Id, out var max) && (max.Max.Source != OneRepMaxSource.Recorded || max.Max.Converted);

    protected async Task LoadMaxes(DateOnly day) => _maxes = (await SessionMaxes.Load(Db, Catalogue)).OfAll(day);

    /// <summary>The groups of the choice of movements, in order; a rest is not a movement of a round here.</summary>
    public IReadOnlyList<(string Group, IReadOnlyList<MovementChoice> Movements)> Groups =>
        [.. ((string[])["gymnastics", "weights", "cardio", MovementChoices.Other])
            .Select(g => (g, (IReadOnlyList<MovementChoice>)[.. Choices.All.Where(m => m.Group == g && !m.IsRest)]))
            .Where(g => g.Item2.Count > 0)];

    /// <summary>What a search compares: the name and the other names of a movement, apart from one another.</summary>
    public string SearchKeys(MovementChoice movement) => string.Join('|', [MovementChoices.SearchKey(movement.Name), .. aliases.KeysOf(movement.Name)]);

    /// <summary>"arm" or "leg" for a movement whose reps are those of each side in a Renfo (#995); null for any other.</summary>
    public string? PerSide(MovementChoice movement) => Catalogue.Find(Movement.KeyOf(movement.Name))?.PerSide;

    /// <summary>What a set of the movement is counted in: calories, metres, seconds, or reps.</summary>
    public static string CountOf(MovementChoice movement) => movement.DefaultUnit switch
    {
        QuantityUnit.Cal => "cal",
        QuantityUnit.M => "m",
        QuantityUnit.Second or QuantityUnit.Minute => "s",
        _ => "reps",
    };

    /// <summary>The load or the height the movement takes, which says how it is chosen; null for none.</summary>
    public static string? LoadOf(MovementChoice movement) => Standards.For(movement.Implements, movement.DefaultUnit) switch
    {
        StandardKind.Box => "box",
        StandardKind.Dumbbell => "dumbbell",
        StandardKind.Kettlebell => "kettlebell",
        _ when movement.DefaultUnit != QuantityUnit.Kg => null,
        _ => movement.Implements?.Contains("wall-ball-target") == true ? "ball" : "barbell",
    };

    /// <summary>The values offered for a load, the one chosen at first, and its unit.</summary>
    public IReadOnlyList<(string Load, string Unit, IReadOnlyList<decimal> Values, decimal Default, bool Pair)> Loads =>
    [
        ("dumbbell", "kg", Standards.DumbbellKg, DefaultFor(StandardKind.Dumbbell), true),
        ("kettlebell", "kg", Standards.KettlebellKg, DefaultFor(StandardKind.Kettlebell), true),
        ("ball", "kg", BallKg, Athlete?.Sex == Sex.Women ? BallKg[0] : BallKg[^1], false),
        ("box", "cm", Standards.BoxCm, DefaultFor(StandardKind.Box), false),
    ];

    private decimal DefaultFor(StandardKind kind) => NewPartView().DefaultFor(kind);
}
