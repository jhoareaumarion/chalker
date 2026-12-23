using System.Security.Cryptography;
using System.Text;
using Chalker.Domain;

namespace Chalker.Comparison;

/// <summary>
/// Made-up data to build cases with; nothing in it comes from an athlete. A subject that needs more builds it in its own
/// file: the cases of every subject change with this one.
/// </summary>
internal static class MadeUp
{
    private static readonly HashSet<Guid> Movements = [];

    /// <summary>When everything made up was created, unless a case says otherwise.</summary>
    public static readonly DateTimeOffset Created = new(2026, 1, 5, 8, 0, 0, TimeSpan.Zero);

    /// <summary>
    /// A movement of the catalogue. Its id comes from its name, so it is the same in every case and every run, and rules
    /// that order by id can be compared.
    /// </summary>
    public static Movement Movement(string name, bool isLift = false)
    {
        var movement = Domain.Movement.Seeded(name, isLift, Created);
        var id = new Guid(SHA256.HashData(Encoding.UTF8.GetBytes(movement.NameKey)).AsSpan(0, 16));
        typeof(Movement).GetProperty(nameof(Domain.Movement.Id))!.SetValue(movement, id);
        Movements.Add(id);
        return movement;
    }

    public static Movement Lift(string name) => Movement(name, isLift: true);

    public static bool IsMovement(Guid id) => Movements.Contains(id);

    public static RepMaxRecord Record(Movement lift, int reps, decimal loadKg, DateOnly on, DateTimeOffset? created = null) =>
        RepMaxRecord.Create(lift.Id, new(reps, loadKg, on, null), created ?? Created);

    /// <summary>
    /// A session done, ready to give to a rule: its parts are written as typed in the form of the site, which checks them,
    /// and the app reads the result, so a rule is ported without the form.
    /// </summary>
    public static Session Session(DateTime at, params PartFields[] parts) => Create(at, parts, planned: false);

    /// <summary>A planned session: its parts have no score.</summary>
    public static Session Plan(DateTime at, params PartFields[] parts) => Create(at, parts, planned: true);

    private static Session Create(DateTime at, PartFields[] parts, bool planned)
    {
        var (valid, errors) = SessionInput.Validate(at, null, parts, now: at, planned);
        return valid is null
            ? throw new InvalidOperationException("The made-up session is refused: " + string.Join(", ", errors))
            : Domain.Session.Create(valid, new DateTimeOffset(at, TimeSpan.Zero));
    }
}
