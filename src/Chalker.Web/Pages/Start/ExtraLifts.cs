using Chalker.Domain;
using Chalker.Web.BodyMap;
using Chalker.Web.Data;
using Microsoft.EntityFrameworkCore;

namespace Chalker.Web.Pages.Start;

/// <summary>The lifts of the catalogue other than the six of step 2, which the athlete can add (#513).</summary>
internal static class ExtraLifts
{
    /// <summary>The form field that carries the slug of each lift added.</summary>
    public const string AddedField = "added";

    private static readonly HashSet<string> Main = [.. MaxesModel.LiftNames.Select(Movement.KeyOf)];

    /// <summary>Every other lift, A to Z.</summary>
    public static async Task<IReadOnlyList<(string Slug, string Name)>> Catalogue(ChalkerDbContext db) =>
    [
        .. (await db.Movements.AsNoTracking().Where(m => m.IsLift).OrderBy(m => m.NameKey).Select(m => new { m.Name, m.NameKey }).ToListAsync())
            .Where(m => !Main.Contains(m.NameKey))
            .Select(m => (BodyMapMarkup.Slug(m.Name), m.Name)),
    ];

    /// <summary>The lifts added that the form sent: only those of the catalogue, once each, in its order.</summary>
    public static async Task<IReadOnlyList<(string Slug, string Name)>> Added(ChalkerDbContext db, IFormCollection form)
    {
        var sent = form[AddedField].ToHashSet();
        return [.. (await Catalogue(db)).Where(l => sent.Contains(l.Slug))];
    }
}
