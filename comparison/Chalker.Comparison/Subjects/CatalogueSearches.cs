using Chalker.Domain;

namespace Chalker.Comparison.Subjects;

/// <summary>What the catalogues are asked, on the files of <c>seed/</c>, and their fixed lists.</summary>
internal sealed class CatalogueSearches : Subject
{
    protected override IEnumerable<Case> Cases()
    {
        yield return new("The fixed lists", new { ask = "constants" }, () => new
        {
            MovementCatalogue.Families,
            MovementCatalogue.ImplementNames,
            MovementCatalogue.Patterns,
            MovementCatalogue.Groups,
            MovementCatalogue.Muscles,
            Domain.Movement.NameMinLength,
            Domain.Movement.NameMaxLength,
            LiftInterference.ExplicitReasons,
            SkillAchievement.KeyMaxLength,
            levels = BenchmarkCatalogue.Levels.Select(l => new { l.Level, l.Code }),
        });

        var codes = new[] { null, "", "rx", "scaled", "beginner", "Rx", "elite" };
        yield return new("Levels of a benchmark by code", new { ask = "codes", codes }, () => new
        {
            found = codes.Select(BenchmarkCatalogue.LevelFromCode),
            codes = Enum.GetValues<BenchmarkLevel>().Select(BenchmarkCatalogue.Code),
        });

        var names = new[] { null, "", " ", "a", "ab", "  a  ", " ab ", "a\u0085", "a\ufeff", new string('a', 60), new string('a', 61), $" {new string('a', 60)} ", "😀" };
        yield return new("Names of a movement", new { ask = "names", names }, () => names.Select(Domain.Movement.IsValidName));

        string[] keys = [.. MadeUp.Movements.All.Select(m => Domain.Movement.KeyOf(m.Name)), "zercher carry", "", "constructor", "Back squat"];
        yield return new("Ladders of the movements", new { ask = "ladders", keys }, () => keys.Select(k => MadeUp.Movements.LadderOf(k)?.Select(m => m.Name)));

        string[] skills = [.. MadeUp.Skills.All.Select(s => s.Name), "PULL-UP", "Pull up", "Chest to bar pull up", "Single-under", "Single under", "Zorg", ""];
        yield return new("Movements of the skills", new { ask = "movements", names = skills }, () => skills.Select(n => MadeUp.Movements.OfSkill(new Skill("a", n, "a", []))?.Name));

        var lifts = MadeUp.AllMovements.Where(m => m.IsLift).ToList();
        Case Ratios(string name, Movement lift, params Movement[] others) => new($"Ratios of {name}", new { ask = "ratios", lift, lifts = others }, () =>
            MadeUp.Movements.RatiosFor(lift, others).Select(r => new { id = r.Key, ratio = r.Value }));
        foreach (var lift in lifts)
        {
            yield return Ratios(lift.Name, lift, [.. lifts]);
        }

        var clean = MadeUp.Lift("Clean");
        var power = MadeUp.Lift("Power clean");
        var own = MadeUp.WithId(Domain.Movement.AddedBy(MadeUp.Id("Someone"), "Clean", true, MadeUp.Created), "A clean of an athlete");
        var completed = MadeUp.WithId(Domain.Movement.AddedBy(MadeUp.Id("Someone"), "Power clean", true, MadeUp.Created), "A completed clean");
        completed.Complete(MadeUp.Created);
        yield return Ratios("a lift that is not among the lifts", clean, power);
        yield return Ratios("a lift alone", clean);
        yield return Ratios("a lift given twice", clean, power, power, clean);
        yield return Ratios("a lift of an athlete", own, clean, power);
        yield return Ratios("lifts of an athlete and one the seed completed", clean, own, completed);
        yield return Ratios("a lift the seed completed", completed, clean);
        yield return Ratios("a movement that is not a lift", MadeUp.Movement("Plank"), clean);

        static Movement Twin(Movement movement) => MadeUp.WithId(movement, "Two movements of one id");
        var first = Twin(Domain.Movement.Seeded("Power clean", true, MadeUp.Created));
        var second = Twin(Domain.Movement.Seeded("Hang clean", true, MadeUp.Created));
        var unseeded = Twin(Domain.Movement.AddedBy(MadeUp.Id("Someone"), "Power clean", true, MadeUp.Created));
        yield return Ratios("two movements of one id, the first counts", clean, first, second);
        yield return Ratios("two movements of one id, the first without a ratio", clean, unseeded, second);

        string[] known = [.. MadeUp.Skills.All.Select(s => s.Key), "", "constructor", "Pull-up"];
        yield return new("Skills by key", new { ask = "skills", keys = known }, () => known.Select(k => MadeUp.Skills.Find(k)?.Name));

        string[][] sets =
        [
            [],
            ["ring-row"],
            ["ring-row", "strict-pull-up"],
            [.. MadeUp.Skills.All.Select(s => s.Key)],
            [.. MadeUp.Skills.All.Where((_, i) => i % 2 == 0).Select(s => s.Key)],
            [.. MadeUp.Skills.All.Where((_, i) => i % 3 == 0).Select(s => s.Key).Reverse(), "zorg"],
        ];
        yield return new("Level of an athlete", new { ask = "level", sets }, () => sets.Select(set => MadeUp.Skills.Level(set.ToHashSet(StringComparer.Ordinal)).Select(s => s.Key)));

        string?[] areas = [null, "", "constructor", .. MadeUp.Places.All.SelectMany(p => p.Areas).Select(a => a.Key), .. MadeUp.Places.All.Select(p => p.Key)];
        yield return new("Areas by key", new { ask = "areas", keys = areas }, () => areas.Select(k => MadeUp.Places.FindArea(k)));
    }
}
