using Chalker.Domain;

namespace Chalker.Comparison.Subjects;

/// <summary>The settings of an athlete, their limits and their order of the skillsets: <see cref="Athlete"/>.</summary>
internal sealed class Athletes : Subject
{
    private static readonly IReadOnlyList<Skillset> Skillsets = MadeUp.Skills.Skillsets;

    protected override IEnumerable<Case> Cases()
    {
        yield return new("A new athlete", new { rule = "new" }, () => Settings(New()));
        yield return new("The lists and limits", new { rule = "constants" }, () => new
        {
            countdowns = Athlete.Countdowns,
            partRests = Athlete.PartRests,
            bars = Athlete.Bars,
            minHeightCm = Athlete.MinHeightCm,
            maxHeightCm = Athlete.MaxHeightCm,
        });

        foreach (var seconds in new short[] { 0, 2, 3, 4, 5, 6 })
        {
            yield return Choice("countdown", seconds, a => a.ChooseCountdown(seconds));
        }

        foreach (var seconds in new short[] { 0, 59, 60, 61, 119, 120, 180, 240, 300, 301 })
        {
            yield return Choice("partRest", seconds, a => a.ChoosePartRest(seconds));
        }

        foreach (var kg in new short[] { -10, 0, 5, 10, 14, 15, 20, 25 })
        {
            yield return Choice("bar", kg, a => a.ChooseBar(kg));
        }

        foreach (var target in new int?[] { null, -1, 0, 1, 4, 7, 8 })
        {
            yield return Choice("weeklyTarget", target, a => a.ChooseWeeklyTarget(target));
        }

        foreach (var cm in new int?[] { null, 0, 99, 100, 175, 250, 251 })
        {
            yield return Choice("height", cm, a => a.ChooseHeight(cm));
        }

        foreach (var sex in new[] { Sex.Women, Sex.Men })
        {
            yield return Choice("sex", sex, a => { a.ChooseSex(sex); return true; });
        }

        foreach (var shown in new[] { true, false })
        {
            yield return Choice("showWeightWithPrs", shown, a => { a.ShowWeightWithPrs(shown); return true; });
        }

        foreach (var sensor in new[] { null, "chest", "wrist", "", "Chest", "elbow" })
        {
            yield return Choice("polarSensor", sensor, a => a.ChoosePolarSensor(sensor));
            yield return Choice("garminSensor", sensor, a => a.ChooseGarminSensor(sensor));
        }

        yield return Defaults("Other standard values", 75m, 22.5m, 32m);
        yield return Defaults("The first standard values", 50m, 10m, 4m);
        yield return Defaults("A standard value written with more decimals", 60.00m, 12.50m, 16.0m);
        yield return Defaults("A box that is not standard", 61m, 10m, 16m);
        yield return Defaults("A dumbbell that is not standard", 50m, 11m, 16m);
        yield return Defaults("A kettlebell that is not standard", 50m, 10m, 17m);

        yield return Order("No order yet", null);
        yield return Order("Every skillset placed", [.. Skillsets.Reverse().Select(s => s.Key)]);
        yield return Order("Some skillsets never placed", ["rope", "core"]);
        yield return Order("A skillset no longer in the tree", ["gone", "legs"]);
        yield return Order("An empty order", []);

        var first = Skillsets[0].Key;
        var last = Skillsets[^1].Key;
        foreach (var (name, order) in new (string, string[]?)[] { ("the order of the tree", null), ("some placed", ["rope", "gone", "core"]) })
        {
            foreach (var key in new[] { first, "rope", "core", last, "gone", "unknown" })
            {
                foreach (var step in new[] { -2, -1, 0, 1, 2 })
                {
                    yield return Move($"Move {key} by {step}, from {name}", order, key, step);
                }
            }
        }
    }

    private static Athlete New() => Athlete.FirstSignIn("issuer", "subject", "Someone", MadeUp.Created);

    private static object Settings(Athlete a) => new
    {
        skillsetOrder = a.SkillsetOrder,
        defaultBoxCm = a.DefaultBoxCm,
        defaultDumbbellKg = a.DefaultDumbbellKg,
        defaultKettlebellKg = a.DefaultKettlebellKg,
        countdownSeconds = a.CountdownSeconds,
        partRestSeconds = a.PartRestSeconds,
        weeklyTarget = a.WeeklyTarget,
        barKg = a.BarKg,
        sex = a.Sex,
        heightCm = a.HeightCm,
        showsWeightWithPrs = a.ShowsWeightWithPrs,
        polarSensor = a.PolarSensor,
        garminSensor = a.GarminSensor,
    };

    /// <summary>Every setting already chosen, so that a refused choice, or a null, is seen.</summary>
    private static Athlete Chosen()
    {
        var athlete = New();
        athlete.ChooseDefaults(50m, 10m, 4m);
        athlete.ChooseCountdown(5);
        athlete.ChoosePartRest(300);
        athlete.ChooseWeeklyTarget(3);
        athlete.ChooseBar(15);
        athlete.ChooseSex(Sex.Women);
        athlete.ChooseHeight(180);
        athlete.ShowWeightWithPrs(false);
        athlete.ChoosePolarSensor("wrist");
        athlete.ChooseGarminSensor("chest");
        return athlete;
    }

    private static Case Choice(string rule, object? value, Func<Athlete, bool> choose)
    {
        var athlete = Chosen();
        return new($"{rule}: {value switch { null => "none", "" => "empty", _ => value }}", new { rule, value, athlete = Settings(athlete) },
            () => choose(athlete) ? Settings(athlete) : null);
    }

    private static Case Defaults(string name, decimal boxCm, decimal dumbbellKg, decimal kettlebellKg)
    {
        var athlete = Chosen();
        return new(name, new { rule = "defaults", value = new { boxCm, dumbbellKg, kettlebellKg }, athlete = Settings(athlete) }, () =>
        {
            var chosen = athlete.ChooseDefaults(boxCm, dumbbellKg, kettlebellKg);
            return chosen
                ? new { athlete = Settings(athlete), defaultFor = Enum.GetValues<StandardKind>().Select(k => new { kind = k, value = athlete.DefaultFor(k) }) }
                : null;
        });
    }

    private static Athlete Ordered(string[]? order)
    {
        var athlete = New();
        typeof(Athlete).GetProperty(nameof(Athlete.SkillsetOrder))!.SetValue(athlete, order);
        return athlete;
    }

    private static Case Order(string name, string[]? order) =>
        new(name, new { rule = "order", athlete = Settings(Ordered(order)) }, () => Ordered(order).InMyOrder(Skillsets).Select(s => s.Key));

    private static Case Move(string name, string[]? order, string key, int step)
    {
        var athlete = Ordered(order);
        return new(name, new { rule = "move", value = new { key, step }, athlete = Settings(athlete) },
            () => athlete.MoveSkillset(Skillsets, key, step) ? Settings(athlete) : null);
    }
}
