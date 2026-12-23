using System.Text.Json;
using Chalker.Domain;

namespace Chalker.Comparison.Subjects;

/// <summary>
/// The checks of the seed files: <c>Parse</c> of the four catalogues, on broken files and on small ones that show the
/// defaults. A file that cannot be read says so without the words of System.Text.Json, which the app does not have.
/// </summary>
internal sealed class CatalogueFiles : Subject
{
    private const string Lift = """ "name": "Front squat", "lift": true, "family": "squat", "muscles": {} """;

    private const string Other = """ "name": "Plank", "lift": false, "group": "gymnastics", "muscles": {} """;

    private const string Rest = """ "name": "Rest", "lift": false, "group": "rest", "rest": true """;

    protected override IEnumerable<Case> Cases() => Movements().Concat(Skills()).Concat(Benchmarks()).Concat(Places());

    private static Case File(string catalogue, string name, string json, bool movements = false) =>
        new($"{catalogue}: {name}", new { catalogue, json, movements }, () =>
        {
            try
            {
                return new { errors = (IEnumerable<string>?)null, entries = Read(catalogue, json, movements) };
            }
            catch (InvalidCatalogueException e)
            {
                return new { errors = (IEnumerable<string>?)e.Errors.Select(x => x.StartsWith("The file is not valid: ", StringComparison.Ordinal) ? "The file is not valid" : x).ToList(), entries = (object?)null };
            }
        });

    private static object? Read(string catalogue, string json, bool movements) => catalogue switch
    {
        "movement" => MovementCatalogue.Parse(json).All,
        "skill" => SkillCatalogue.Parse(json, movements ? MadeUp.Movements : null).Skillsets,
        "benchmark" => BenchmarkCatalogue.Parse(json, MadeUp.Movements).All,
        _ => PlaceCatalogue.Parse(json).All,
    };

    private static IEnumerable<Case> Movements()
    {
        Case Of(string name, params string[] entries) => File("movement", name, $$"""{ "movements": [{{string.Join(", ", entries.Select(e => $"{{{e}}}"))}}] }""");
        Case Text(string name, string json) => File("movement", name, json);
        string Named(string name) => $""" "name": {JsonSerializer.Serialize(name)}, "lift": false, "group": "weights", "muscles": {"{}"} """;
        string Squat(string name, string more = "") => $""" "name": "{name}", "lift": true, "family": "squat", "muscles": {"{}"}{more} """;
        string Support(params string[] names) => $""", "supportedBy": [{string.Join(", ", names.Select(n => $$"""{ "movement": "{{n}}", "level": "support", "evidence": "inference" }"""))}]""";
        string Pair(string lift, string level = "strong", string reason = "leg-drive") => $$"""{ "lift": "{{lift}}", "level": "{{level}}", "reason": "{{reason}}" }""";

        yield return Text("not JSON", "{");
        yield return Text("a comment", """{ "movements": [] /* none */ }""");
        yield return Text("a trailing comma", """{ "movements": [], }""");
        yield return Text("an unknown property", """{ "movements": [], "other": 1 }""");
        yield return Text("a property in other capitals", """{ "Movements": [] }""");
        yield return Text("null", "null");
        yield return Text("no property", "{}");
        yield return Text("no movement", """{ "movements": [] }""");
        yield return Text("a list instead of an object", "[]");
        yield return Of("an unknown property of a movement", Other + """, "colour": "red" """);
        yield return Of("a text for a flag", Other + """, "drop": "yes" """);
        yield return Of("a number for a text", """ "name": 3, "lift": false, "group": "weights", "muscles": {} """);
        yield return Of("a decimal rung", Other + """, "ladder": "plank", "rung": 1.5 """);
        yield return Of("a text ratio", Lift + """, "maxRatio": "0.5" """);
        yield return Of("the smallest movements and their defaults", Lift, Other, Rest);
        yield return Of("every property of a lift",
            Squat("Back squat", """, "variantOf": "squat", "maxRatio": 1, "drop": true, "isolation": true, "techniqueLimited": true, "pattern": "squat", "contains": ["hinge"], "interferesWith": [{ "lift": "front squat", "level": "moderate", "reason": "overhead-squat-position" }], "implements": ["box"], "unit": "kg" """ + Support("plank")),
            Squat("Front squat", """, "variantOf": "squat", "maxRatio": 0.85 """), Other);
        yield return Of("every property of a movement",
            Other + """, "unit": "cal/h", "implements": ["box", "dumbbell"], "power": true, "muscles": null """.Replace(""", "muscles": null""", ""),
            """ "name": "Lunge", "lift": false, "group": "weights", "muscles": { "principal": ["quads"], "secondary": ["glutes"], "support": ["abs"] }, "perSide": "leg", "ladder": "lunge", "rung": 1, "unit": "kg", "implements": ["barbell"], "drop": true """,
            """ "name": "Walking lunge", "lift": false, "group": "weights", "muscles": { "principal": null }, "perSide": "arm", "ladder": "lunge", "rung": 2 """);
        yield return Of("names of one and two characters", Named("a"), Named("ab"));
        yield return Of("names of 60 and 61 characters", Named(new string('a', 60)), Named(new string('b', 61)));
        yield return Of("a name of spaces only, and none", Named("   "), """ "lift": false, "group": "weights", "muscles": {} """);
        yield return Of("a name with spaces around", Named(" Row"), Named("Curl\u0085"));
        yield return Of("a name listed twice", Named("Row"), Named("ROW"));
        yield return Of("no lift flag", """ "name": "Row", "group": "weights", "muscles": {} """);
        yield return Of("lifts without a family, with an unknown one, with a group",
            """ "name": "A1", "lift": true, "muscles": {} """, """ "name": "A2", "lift": true, "family": "curl", "muscles": {} """, Squat("A3", """, "group": "weights" """));
        yield return Of("movements without a group, with an unknown one, with a family",
            """ "name": "A1", "lift": false, "muscles": {} """, """ "name": "A2", "lift": false, "group": "yoga", "muscles": {} """, Other + """, "family": "squat" """);
        yield return Of("an unknown unit", Other + """, "unit": "km" """);
        yield return Of("unknown implements", Other + """, "implements": ["ball", "box", "sled"] """);
        yield return Of("a dumbbell and a kettlebell", Other + """, "implements": ["dumbbell", "kettlebell"] """);
        yield return Of("ratios at their limits", Squat("A1", """, "maxRatio": 0 """), Squat("A2", """, "maxRatio": 1.01 """), Squat("A3", """, "maxRatio": -0.5 """), Squat("A4", """, "maxRatio": 0.01 """), Squat("A5", """, "maxRatio": 1 """));
        yield return Of("a ratio on a movement", Other + """, "maxRatio": 0.5 """);
        yield return Of("a drop without a barbell, and with one, and of a lift", Other + """, "drop": true """, Named("Barbell roll") + """, "implements": ["barbell"], "drop": true """, Squat("A1", """, "drop": true """), Named("Kept") + """, "drop": false """);
        yield return Of("keys that are not in kebab case", Other + """, "variantOf": "Over head" """, Named("A1") + """, "ladder": "push_up", "rung": 1 """, Named("A2") + """, "ladder": "push_up", "rung": 2 """);
        yield return Of("a key with a line break at its end", Other + """, "variantOf": "row\n" """, Named("A1") + """, "variantOf": "row\n" """);
        yield return Of("a ladder without a rung and a rung without a ladder", Other + """, "ladder": "plank" """, Named("A1") + """, "rung": 1 """);
        yield return Of("a rung below 1", Named("A1") + """, "ladder": "a", "rung": 0 """, Named("A2") + """, "ladder": "a", "rung": 1 """);
        yield return Of("a ladder of one rung", Other + """, "ladder": "plank", "rung": 2 """);
        yield return Of("a ladder with a rung twice", Named("A1") + """, "ladder": "a", "rung": 2 """, Named("A2") + """, "ladder": "a", "rung": 2 """);
        yield return Of("a ladder with a gap, its rungs not in order", Named("A1") + """, "ladder": "a", "rung": 10 """, Named("A2") + """, "ladder": "a", "rung": 2 """, Named("A3") + """, "ladder": "a", "rung": 1 """);
        yield return Of("rungs that are a lift, a rest or not counted in reps",
            Squat("A1", """, "ladder": "a", "rung": 1 """), Rest + """, "ladder": "a", "rung": 2 """,
            Named("A3") + """, "ladder": "a", "rung": 3, "unit": "s" """, Named("A4") + """, "ladder": "a", "rung": 4, "unit": "min" """,
            Named("A5") + """, "ladder": "a", "rung": 5, "unit": "cal" """, Named("A6") + """, "ladder": "a", "rung": 6, "unit": "cal/h" """,
            Named("A7") + """, "ladder": "a", "rung": 7, "unit": "m" """, Named("A8") + """, "ladder": "a", "rung": 8, "unit": "cm" """);
        yield return Of("sides that are not arm or leg", Other + """, "perSide": "hand" """);
        yield return Of("sides of what has no reps",
            Squat("A1", """, "perSide": "arm" """), Rest + """, "perSide": "arm" """,
            Named("A3") + """, "perSide": "arm", "unit": "s" """, Named("A4") + """, "perSide": "arm", "unit": "min" """,
            Named("A5") + """, "perSide": "arm", "unit": "cal" """, Named("A6") + """, "perSide": "arm", "unit": "cal/h" """,
            Named("A7") + """, "perSide": "arm", "unit": "m" """, Named("A8") + """, "perSide": "arm", "unit": "cm" """);
        yield return Of("isolation and power", Other + """, "isolation": true, "power": true """);
        yield return Of("supports and technique on a movement", Other + Support("Plank"), Named("A1") + """, "techniqueLimited": false """);
        yield return Of("technique without a support", Squat("A1", """, "techniqueLimited": true """), Squat("A2", """, "techniqueLimited": true, "supportedBy": [] """), Squat("A3", """, "techniqueLimited": false """));
        yield return Of("patterns on a movement", Other + """, "pattern": "squat" """, Named("A1") + """, "contains": [] """, Named("A2") + """, "interferesWith": [] """);
        yield return Of("unknown patterns", Squat("A1", """, "pattern": "pull", "contains": ["push", "hinge"] """));
        yield return Of("contains without a pattern", Squat("A1", """, "contains": ["hinge"] """), Squat("A2", """, "contains": [] """));
        yield return Of("a rest with what it cannot have", Rest + """, "muscles": {} """, """ "name": "R2", "lift": false, "group": "rest", "rest": true, "unit": "s" """,
            """ "name": "R3", "lift": false, "group": "rest", "rest": true, "implements": ["box"] """, """ "name": "R4", "lift": true, "family": "squat", "group": "rest", "rest": true """,
            """ "name": "R5", "lift": false, "group": "rest", "rest": true, "variantOf": "r" """, """ "name": "R6", "lift": false, "group": "rest", "rest": true, "isolation": true """,
            """ "name": "R7", "lift": false, "group": "rest", "rest": true, "power": true """, """ "name": "R8", "lift": false, "group": "weights", "rest": true """, """ "name": "R9", "lift": false, "group": "rest", "rest": true, "implements": [] """);
        yield return Of("a movement in the rest group", """ "name": "Sleep", "lift": false, "group": "rest", "muscles": {} """);
        yield return Of("no muscles", """ "name": "Sled", "lift": false, "group": "weights" """);
        yield return Of("muscles unknown or listed twice", """ "name": "Sled", "lift": false, "group": "weights", "muscles": { "principal": ["neck", "abs", "neck"], "secondary": ["abs", "quads"], "support": ["quads", "feet"] } """);
        yield return Of("supports that are wrong",
            Squat("Back squat", Support("Plank", "PLANK", "back squat", "Sled", "Rest")), Squat("A1", """, "supportedBy": [{ "level": "principal", "evidence": "emg", "fallback": true }] """), Other, Rest);
        yield return Of("a support of two movements of one name, the first not a rest", Squat("Back squat", Support("Sled")), Named("Sled"), """ "name": "SLED", "lift": false, "group": "rest", "rest": true """);
        yield return Of("a pair of two movements of one name, the first a lift", Squat("Back squat", $""", "interferesWith": [{Pair("Sled")}] """), Squat("Sled"), Named("SLED"));
        yield return Of("a support in other capitals, without level or evidence", Squat("Back squat", """, "supportedBy": [{ "movement": "Plank", "level": "Secondary" }, { "movement": "Sled" }] """), Other, Named("Sled"));
        yield return Of("a support with an unknown level", Squat("Back squat", """, "supportedBy": [{ "movement": "Plank", "level": "main" }] """), Other);
        yield return Of("a support with a null level", Squat("Back squat", """, "supportedBy": [{ "movement": "Plank", "level": null }] """), Other);
        yield return Of("pairs that are wrong",
            Squat("Back squat", $""", "interferesWith": [{Pair("Deadlift")}, {Pair("deadlift", "weak", "none")}, {Pair("Back squat", "moderate")}, {Pair("Sled")}, {Pair("Plank")}] """),
            Squat("Deadlift", """, "interferesWith": [{}] """), Other);
        yield return Of("a variant alone in its family", Squat("A1", """, "variantOf": "squat" """), Squat("A2", """, "variantOf": "row" """), Squat("A3", """, "variantOf": "row" """));
        yield return Of("several problems, in order", Named("a"), """ "name": "Sled" """, Other + """, "ladder": "plank", "rung": 1, "variantOf": "p" """);
    }

    private static IEnumerable<Case> Skills()
    {
        Case Of(string name, params string[] skills) => File("skill", name, $$"""{ "skillsets": [ { "key": "pulling", "skills": [{{string.Join(", ", skills.Select(s => $"{{{s}}}"))}}] } ] }""");
        Case Linked(string name, params string[] skills) => File("skill", name, $$"""{ "skillsets": [ { "key": "pulling", "skills": [{{string.Join(", ", skills.Select(s => $"{{{s}}}"))}}] } ] }""", movements: true);
        Case Text(string name, string json) => File("skill", name, json);
        string Skill(string key, string more = "") => $""" "key": "{key}", "name": "A"{more} """;
        string After(string key, params string[] requires) => Skill(key, $""", "requires": [{string.Join(", ", requires.Select(r => $"\"{r}\""))}]""");
        string At(string key, int column, string more = "") => Skill(key, $$""", "place": { "column": {{column}} }{{more}}""");

        yield return Text("not JSON", "{");
        yield return Text("null", "null");
        yield return Text("no skill", """{ "skillsets": [] }""");
        yield return Text("a skillset without a skill", """{ "skillsets": [ { "key": "a" } ] }""");
        yield return Text("skillset keys that are not unique slugs", """{ "skillsets": [ { "key": "a" }, { "key": "a" }, { "key": "B" }, {}, { "key": "c", "skills": [ { "key": "x", "name": "X" } ] } ] }""");
        yield return Of("an unknown property", Skill("a", """, "level": 1 """));
        yield return Of("the smallest skill and its defaults", Skill("a"));
        yield return Of("every property of a skill",
            At("a", 1),
            Skill("b", """, "requires": ["a"], "place": { "column": 2, "row": 3 }, "goal": { "amount": 5, "unit": "REPSPERLEG" }, "levels": [1, 3, 5], "noRenfo": true, "supportedBy": [{ "movement": "DB Row", "level": "principal", "evidence": "weakTraining" }, { "movement": "Arch hold", "fallback": true }], "regressions": [{ "movement": "Ring row", "evidence": "coaching", "instruction": "more-upright" }] """),
            At("c", 0, """, "goal": { "amount": 30, "unit": "seconds" } """));
        yield return Of("a goal without amount or unit", Skill("a", """, "goal": {} """));
        yield return Of("a goal of 0", Skill("a", """, "goal": { "amount": 0 } """));
        yield return Of("a place without a column", Skill("a", """, "place": { "row": 1 } """));
        yield return Of("a null column", Skill("a", """, "place": { "column": null } """));
        yield return Of("an unknown unit of a goal", Skill("a", """, "goal": { "amount": 1, "unit": "kg" } """));
        yield return Of("levels that are empty", Skill("a", """, "goal": { "amount": 5 }, "levels": [] """));
        yield return Of("levels from 0", Skill("a", """, "goal": { "amount": 5 }, "levels": [0, 5] """));
        yield return Of("levels that do not increase", Skill("a", """, "goal": { "amount": 5 }, "levels": [1, 5, 5] """));
        yield return Of("levels that stop before the goal", Skill("a", """, "goal": { "amount": 5 }, "levels": [1, 4] """));
        yield return Of("levels without a goal", Skill("a", """, "levels": [1] """));
        yield return Of("a single level", Skill("a", """, "goal": { "amount": 1 }, "levels": [1] """));
        yield return Of("keys that are not slugs", Skill("A"), At("a-", 1), """ "name": "A", "place": { "column": 2 } """);
        yield return Of("keys of 64 and 65 characters", Skill(new string('a', 64)), At(new string('b', 65), 1));
        yield return Of("a key with a line break", Skill("a\\n"));
        yield return Of("a key listed twice", Skill("a"), At("a", 1));
        yield return Of("no name, and a blank one", """ "key": "a" """, """ "key": "b", "name": "\u0085 ", "place": { "column": 1 } """);
        yield return Of("supports listed twice", Skill("a", """, "supportedBy": [{ "movement": "Row" }, { "movement": "row", "fallback": true }, {}, {}] """));
        yield return Linked("supports that are not movements", Skill("pull-up", """, "noRenfo": true, "supportedBy": [{ "movement": "Zorg" }, { "movement": "Rest" }, { "movement": "plank" }] """));
        yield return Linked("regressions of a skill without a Renfo", Skill("a", """, "noRenfo": true, "regressions": [{ "movement": "Ring row" }] """));
        yield return Linked("a skill without regressions or a movement of its name", """ "key": "a", "name": "Zorg" """);
        yield return Linked("regressions that are wrong",
            """ "key": "a", "name": "Pull up", "regressions": [{ "movement": "Ring row" }, { "movement": "ring row" }, { "movement": "Ring row", "instruction": "Low box" }, { "movement": "Zorg" }, { "movement": "Rest" }, {}] """);
        yield return Linked("a movement named with a hyphen", """ "key": "a", "name": "Single-under", "regressions": [{ "movement": "Ring row", "instruction": "a" }, { "movement": "Ring row", "instruction": "b" }] """);
        yield return Of("regressions without movements to check them", Skill("a", """, "regressions": [{ "movement": "Zorg", "instruction": "Not a slug" }] """));
        yield return Of("unknown prerequisites", After("a", "x", "y"));
        yield return Of("a skill that requires itself", After("a", "a"));
        yield return Of("a cycle of three", After("a", "c"), After("b", "a"), After("c", "b"), After("d", "d"));
        yield return Of("a column outside the phone", At("a", 3), At("b", -1), At("c", 2));
        yield return Of("two skills at one place", Skill("a"), Skill("b"));
        yield return Of("a row below 0 is the rank", Skill("a", """, "place": { "column": 0, "row": -1 } """));
    }

    private static IEnumerable<Case> Benchmarks()
    {
        const string Burpee = """{ "movement": "Burpee", "reps": [10] }""";
        static string Version(string parameters, params string[] lines) => $$"""{ {{parameters}}, "lines": [{{string.Join(", ", lines)}}] }""";
        static string Amrap(params string[] lines) => Version(""" "durationSeconds": 600 """, lines);
        Case Text(string name, string json) => File("benchmark", name, json);
        Case Of(string name, params string[] entries) => Text(name, $$"""{ "benchmarks": [{{string.Join(", ", entries)}}] }""");
        static string Entry(string key, string name, string type, string version) => $$"""{ "key": "{{key}}", "name": "{{name}}", "type": "{{type}}", "versions": { "rx": {{version}}, "scaled": {{version}}, "beginner": {{version}} } }""";
        Case Lines(string name, params string[] lines) => Of(name, Entry("a", "A", "amrap", Amrap(lines)));
        static string Line(string movement, string more) => $$"""{ "movement": "{{movement}}", {{more}} }""";
        static string Load(string movement, string men, string women) => Line(movement, $$""" "reps": [1], "load": { "men": {{men}}, "women": {{women}} } """);
        static string Quantity(string movement, string unit, string value) => Line(movement, $$""" "quantities": [{ "unit": "{{unit}}", "value": {{value}} }], "sets": 1 """);

        yield return Text("not JSON", "{");
        yield return Text("null", "null");
        yield return Text("no benchmark", """{ "benchmarks": [] }""");
        yield return Lines("an unknown property", Line("Burpee", """ "rep": [1] """));
        yield return Lines("null reps", Line("Burpee", """ "reps": [null] """));
        yield return Of("the three types",
            Entry("a", "A", "amrap", Amrap(Burpee)),
            Entry("b", "B", "for_time", Version(""" "timeCapSeconds": 600, "description": "Une cible" """, Line("Thruster", """ "reps": [21, 15, 9], "load": { "men": 42.5, "women": 30 } """), Quantity("Run", "m", "400.25"))),
            Entry("c", "C", "emom", Version(""" "intervalSeconds": 60, "intervalCount": 10 """, Line("Row erg", """ "sets": 2, "quantities": [{ "unit": "cal", "value": 12 }, { "unit": "s", "value": 30 }] """))));
        yield return Of("keys that are wrong or listed twice", Entry("A", "A", "amrap", Amrap(Burpee)), Entry("b", "B", "amrap", Amrap(Burpee)), Entry("b", "C", "amrap", Amrap(Burpee)), """{ "name": "D", "type": "nope" }""", Entry("e\\n", "E", "amrap", Amrap(Burpee)));
        yield return Of("names that are wrong or listed twice", Entry("a", " A", "amrap", Amrap(Burpee)), Entry("b", "", "amrap", Amrap(Burpee)), Entry("c", "Émile", "amrap", Amrap(Burpee)), Entry("d", "ÉMILE", "amrap", Amrap(Burpee)), Entry("f", "Zoé", "amrap", Amrap(Burpee)), Entry("g", "zoé", "amrap", Amrap(Burpee)), """{ "key": "e", "type": "nope" }""");
        yield return Of("types that are unknown", """{ "key": "a", "name": "A" }""", Entry("b", "B", "Amrap", Amrap(Burpee)), Entry("c", "C", "constructor", Amrap(Burpee)));
        yield return Of("versions that are missing", """{ "key": "a", "name": "A", "type": "amrap" }""", $$"""{ "key": "b", "name": "B", "type": "amrap", "versions": { "scaled": {{Amrap(Burpee)}} } }""");
        yield return Of("parameters at their lower limits",
            Entry("a", "A", "amrap", Version(""" "durationSeconds": 1 """, Burpee)), Entry("b", "B", "for_time", Version(""" "timeCapSeconds": 1 """, Burpee)), Entry("c", "C", "emom", Version(""" "intervalSeconds": 10, "intervalCount": 1 """, Burpee)));
        yield return Of("parameters at their upper limits",
            Entry("a", "A", "amrap", Version(""" "durationSeconds": 7200 """, Burpee)), Entry("b", "B", "for_time", Version(""" "timeCapSeconds": 7200 """, Burpee)), Entry("c", "C", "emom", Version(""" "intervalSeconds": 600, "intervalCount": 120 """, Burpee)));
        yield return Of("parameters below their limits", Entry("a", "A", "amrap", Version(""" "durationSeconds": 0 """, Burpee)), Entry("b", "B", "emom", Version(""" "intervalSeconds": 9, "intervalCount": 0 """, Burpee)), Entry("c", "C", "for_time", Version(""" "timeCapSeconds": 0 """, Burpee)));
        yield return Of("parameters above their limits", Entry("a", "A", "amrap", Version(""" "durationSeconds": 7201 """, Burpee)), Entry("b", "B", "emom", Version(""" "intervalSeconds": 601, "intervalCount": 121 """, Burpee)), Entry("c", "C", "for_time", Version(""" "timeCapSeconds": 7201 """, Burpee)));
        yield return Of("parameters missing or of another type", Entry("a", "A", "amrap", Version(""" "timeCapSeconds": 60, "intervalSeconds": 60, "intervalCount": 1 """, Burpee)), Entry("b", "B", "emom", Version(""" "durationSeconds": 60 """, Burpee)), Entry("c", "C", "for_time", Version(""" "description": null """, Burpee)));
        yield return Of("descriptions at their limits", Entry("a", "A", "amrap", Version($""" "durationSeconds": 60, "description": "{new string('a', 2000)}" """, Burpee)));
        yield return Of("descriptions beyond their limits", Entry("a", "A", "amrap", Version($""" "durationSeconds": 60, "description": "{new string('a', 2001)}" """, Burpee)), Entry("b", "B", "amrap", Version(""" "durationSeconds": 60, "description": " " """, Burpee)));
        yield return Lines("15 lines", [.. Enumerable.Repeat(Burpee, 15)]);
        yield return Lines("16 lines", [.. Enumerable.Repeat(Burpee, 16)]);
        yield return Lines("no line");
        yield return Lines("movements unknown, written otherwise, the rest, none", Line("Zorg", """ "reps": [1] """), Line("burpee", """ "reps": [1] """), Line("Rest", """ "reps": [1] """), """{ "reps": [1] }""");
        yield return Lines("reps and sets", Line("Burpee", """ "reps": [1], "sets": 1 """), Line("Burpee", """ "reps": [0] """), Line("Burpee", """ "reps": [1000] """), Line("Burpee", """ "reps": [] """), Line("Burpee", """ "sets": 0 """), Line("Burpee", "\"sets\": 21"), """{ "movement": "Burpee" }""");
        yield return Lines("reps and sets at their limits", Line("Burpee", """ "reps": [1, 999] """), Line("Burpee", $""" "reps": [{string.Join(", ", Enumerable.Repeat(1, 20))}] """), Quantity("Run", "m", "1").Replace("\"sets\": 1", "\"sets\": 20"));
        yield return Lines("21 reps in a line", Line("Burpee", $""" "reps": [{string.Join(", ", Enumerable.Repeat(1, 21))}] """));
        yield return Lines("loads that are wrong", Load("Burpee", "10", "10"), Load("Thruster", "0", "10"), Load("Thruster", "10", "0"), Load("Thruster", "500.01", "10"), Load("Thruster", "10", "501"), Load("Thruster", "null", "10"), Line("Thruster", """ "reps": [1], "load": {} """), Load("Zorg", "1", "1"));
        yield return Lines("loads at their limits", Load("Thruster", "500", "0.005"), Load("Back squat", "20", "15"));
        yield return Lines("units that are not those of a quantity", Quantity("Run", "kg", "1"), Quantity("Run", "km", "1"), Line("Run", """ "sets": 1, "quantities": [{ "value": 1 }] """));
        yield return Lines("a quantity on a lift", Quantity("Thruster", "m", "1"));
        yield return Lines("quantities that are wrong", Quantity("Run", "m", "0"), Quantity("Run", "m", "100000"), Quantity("Run", "cm", "201"), Quantity("Run", "m", "1.005"), Quantity("Run", "m", "null"), Line("Run", """ "sets": 1, "quantities": [{ "unit": "m", "value": 1 }, { "unit": "m", "value": 2 }] """));
        yield return Lines("quantities at their limits", Quantity("Run", "m", "99999.99"), Quantity("Run", "cm", "200"), Quantity("Run", "s", "0.01"));
        yield return Lines("a line without reps or quantity", Line("Run", """ "sets": 1, "quantities": [] """));
    }

    private static IEnumerable<Case> Places()
    {
        Case Text(string name, string json) => File("place", name, json);
        Case Of(string name, params string[] places) => Text(name, $$"""{ "places": [{{string.Join(", ", places)}}] }""");
        static string Area(string key, string more = "") => $$"""{ "key": "{{key}}", "name": "A"{{more}} }""";
        static string Place(string key, params string[] areas) => $$"""{ "key": "{{key}}", "name": "P", "areas": [{{string.Join(", ", areas)}}] }""";

        yield return Text("not JSON", "{");
        yield return Text("null", "null");
        yield return Text("no place", """{ "places": [] }""");
        yield return Of("an unknown property", Place("a", Area("b", """, "size": 1 """)));
        yield return Of("every property and the defaults", Place("a", Area("a"), Area("b", """, "implements": ["box", "rings"], "maxBarbellKg": 62.5, "noDrop": true """)));
        yield return Of("keys that are wrong", Place("A", Area("B")), """{ "name": "P", "areas": [{ "name": "A" }] }""", Place("c\\n", Area("c")));
        yield return Of("keys listed twice", Place("a", Area("x"), Area("x")), Place("a", Area("x")));
        yield return Of("names that are missing", """{ "key": "a", "areas": [{ "key": "b", "name": " " }] }""");
        yield return Of("an unknown implement and a maximum of 0", Place("a", Area("b", """, "implements": ["sled"], "maxBarbellKg": 0 """), Area("c", """, "maxBarbellKg": -1 """), Area("d", """, "maxBarbellKg": 0.5 """)));
        yield return Of("a place without an area", Place("a"), """{ "key": "b", "name": "P" }""");
    }
}
