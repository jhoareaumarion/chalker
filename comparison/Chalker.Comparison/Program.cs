using System.Globalization;
using Chalker.Comparison;

// Writes comparison/cases/<subject>.json from the C# rules, which are the reference for the app (ADR 0066).
//   dotnet run --project comparison/Chalker.Comparison            writes the files
//   dotnet run --project comparison/Chalker.Comparison -- check   fails when a file is not what the rules give (CI)
// How to add a subject: docs/how-to/port-a-rule-to-the-app.md.

// The culture of the site (ADR 0009).
CultureInfo.CurrentCulture = CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("fr-FR");

if (args is not ([] or ["check"]))
{
    await Console.Error.WriteLineAsync("Usage: Chalker.Comparison [check]");
    return 2;
}

var folder = Path.Combine(Root(), "comparison", "cases");
var expected = typeof(Subject).Assembly.GetTypes()
    .Where(t => t.IsSubclassOf(typeof(Subject)) && !t.IsAbstract)
    .Select(t => (Subject)Activator.CreateInstance(t)!)
    .ToDictionary(s => s.Name + ".json", s => s.Write(), StringComparer.Ordinal);
var present = Directory.Exists(folder) ? Directory.GetFiles(folder).Select(f => Path.GetFileName(f)!).ToHashSet(StringComparer.Ordinal) : [];

if (args is ["check"])
{
    var problems = expected.Where(f => !present.Contains(f.Key)).Select(f => $"{f.Key} is missing")
        .Concat(expected.Where(f => present.Contains(f.Key) && File.ReadAllText(Path.Combine(folder, f.Key)) != f.Value).Select(f => $"{f.Key} is not what the C# rules give"))
        .Concat(present.Where(f => !expected.ContainsKey(f)).Select(f => $"{f} has no subject"))
        .Order(StringComparer.Ordinal).ToList();
    foreach (var problem in problems)
    {
        await Console.Error.WriteLineAsync($"comparison/cases/{problem}");
    }

    if (problems.Count > 0)
    {
        await Console.Error.WriteLineAsync("Run: dotnet run --project comparison/Chalker.Comparison. Then read the difference: a rule of the site is frozen (CLAUDE.md).");
        return 1;
    }

    Console.WriteLine($"{expected.Count} files are up to date.");
    return 0;
}

Directory.CreateDirectory(folder);
foreach (var file in present.Where(f => !expected.ContainsKey(f)))
{
    File.Delete(Path.Combine(folder, file));
}

foreach (var (file, text) in expected)
{
    await File.WriteAllTextAsync(Path.Combine(folder, file), text);
}

Console.WriteLine($"Wrote {expected.Count} files.");
return 0;

static string Root()
{
    var folder = new DirectoryInfo(AppContext.BaseDirectory);
    while (folder is not null && !File.Exists(Path.Combine(folder.FullName, "Chalker.slnx")))
    {
        folder = folder.Parent;
    }

    return folder?.FullName ?? throw new InvalidOperationException("Chalker.slnx is in no parent folder.");
}
