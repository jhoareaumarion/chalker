using Chalker.Domain;
using Chalker.Web.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;

namespace Chalker.Web.Pages.Sessions;

/// <summary>The addresses of the steps that start a session from a benchmark (#601), for the pages that lead there.</summary>
internal static class BenchmarkPages
{
    /// <summary>Step 1: the catalogue.</summary>
    public const string Catalogue = "/sessions/benchmarks";

    /// <summary>Step 2: the versions of a benchmark, with <paramref name="version"/> checked.</summary>
    public static string Versions(string key, BenchmarkLevel? version = null) =>
        $"{Catalogue}/{key}" + (version is { } level ? $"?version={BenchmarkCatalogue.Code(level)}" : "");

    /// <summary>The ordinary session form, filled with one version of a benchmark.</summary>
    public static string Form(string key, BenchmarkLevel version) =>
        $"/sessions/new?benchmark={key}&version={BenchmarkCatalogue.Code(version)}";
}

/// <summary>One saved attempt of a benchmark version: a scored part marked with it, on its session's date.</summary>
internal sealed record BenchmarkAttempt(string Key, BenchmarkLevel Level, DateOnly On, TimeOnly At, short Position, SessionPart Part)
{
    /// <summary>
    /// A number that is higher for a better result of the same version, to pick the best one to show: a finished For Time
    /// beats any capped one and is better when shorter; more rounds, then more extra reps, for an AMRAP; more reps for an
    /// EMOM. The comparison proper, with its differences, is #9's.
    /// </summary>
    public long Rank => Part switch
    {
        ForTimePart { TimeSeconds: { } time } => 1_000_000 - time,
        ForTimePart forTime => forTime.RepsAtCap ?? 0,
        AmrapPart amrap => amrap.Rounds * 100_000L + amrap.ExtraReps,
        EmomPart emom => emom.TotalReps ?? 0,
        _ => 0,
    };

    /// <summary>The attempts of the signed-in athlete, every benchmark and version, oldest first.</summary>
    public static async Task<List<BenchmarkAttempt>> Of(ChalkerDbContext db)
    {
        var sessions = await db.Sessions.AsNoTracking().Where(s => !s.IsPlanned && s.Parts.Any(p => p.BenchmarkKey != null)).Include(s => s.Parts).ToListAsync();
        return [.. sessions
            .SelectMany(s => s.Parts.Where(p => p.BenchmarkKey != null && p.BenchmarkVersion != null)
                .Select(p => new BenchmarkAttempt(p.BenchmarkKey!, p.BenchmarkVersion!.Value, s.PerformedOn, s.PerformedAt, p.Position, p)))
            .OrderBy(a => a.On).ThenBy(a => a.At).ThenBy(a => a.Position)];
    }
}

/// <summary>A benchmark in short, as its steps show it (#601): its movements with their schemes, and the loads of the athlete's choice.</summary>
internal static class BenchmarkText
{
    /// <summary>
    /// "21-15-9 Thruster 43 kg, Pull-up": consecutive lines with the same several sets share their scheme; a line with
    /// one set starts with its reps; a line without reps ends with its quantity. Groups with different schemes are
    /// told apart by a semicolon. <paramref name="loads"/> null leaves the loads out.
    /// </summary>
    public static string Lines(BenchmarkVersion version, BenchmarkLoads? loads)
    {
        var groups = new List<(string Scheme, List<string> Names)>();
        foreach (var line in version.Lines)
        {
            var scheme = line.Reps.Any(r => r is null) ? "" : string.Join('-', line.Reps);
            var name = line.Movement + Quantity(line, loads) + (scheme.Length == 0 && line.Sets > 1 ? $" ×{line.Sets}" : "");
            if (scheme.Contains('-') && groups.Count > 0 && groups[^1].Scheme == scheme)
            {
                groups[^1].Names.Add(name);
            }
            else
            {
                groups.Add((scheme, [name]));
            }
        }

        var several = groups.Any(g => g.Scheme.Contains('-'));
        return string.Join(several ? "; " : ", ", groups.Select(g => (g.Scheme.Length == 0 ? "" : g.Scheme + " ") + string.Join(", ", g.Names)));
    }

    private static string Quantity(BenchmarkLine line, BenchmarkLoads? loads) =>
        line.Load is { } load ? (loads is { } chosen ? " " + PartText.QuantityText(load.For(chosen), QuantityUnit.Kg) : "")
        : line.Quantities.Count > 0 ? " " + PartText.QuantityText(line.Quantities[0].Value, line.Quantities[0].Unit)
        : "";

    /// <summary>
    /// The benchmark in one line for the catalogue: "21-15-9 Thruster, Pull-up · cap 12 min", "20 min : 5 Pull-up, ...",
    /// "30 × 1 min : 5 Pull-up, ...".
    /// </summary>
    public static string Summary(Benchmark benchmark, BenchmarkVersion version, BenchmarkLoads? loads, IStringLocalizer<Resources.Sessions> text)
    {
        string Seconds(int s) => s % 60 == 0 ? text["Bench.Min", s / 60].Value : text["Bench.Sec", s].Value;
        var lines = Lines(version, loads);
        return benchmark.Type switch
        {
            PartType.Amrap => text["Bench.Amrap", Seconds(version.DurationSeconds!.Value)].Value + lines,
            PartType.Emom => text["Bench.Emom", version.IntervalCount!.Value, Seconds(version.IntervalSeconds!.Value)].Value + lines,
            _ => version.TimeCapSeconds is { } cap ? $"{lines} · {text["Bench.Cap", Seconds(cap)].Value}" : lines,
        };
    }
}
