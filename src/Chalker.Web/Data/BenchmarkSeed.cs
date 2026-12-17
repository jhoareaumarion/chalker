using Chalker.Domain;

namespace Chalker.Web.Data;

/// <summary>The embedded <c>seed/benchmarks.json</c>. Benchmarks are held in memory and never copied to the database (ADR 0047).</summary>
internal static class BenchmarkSeed
{
    /// <summary>Reads and validates the embedded seed file; throws <see cref="InvalidCatalogueException"/> when it breaks a rule.</summary>
    public static BenchmarkCatalogue LoadCatalogue(MovementCatalogue movements)
    {
        using var stream = typeof(BenchmarkSeed).Assembly.GetManifestResourceStream("seed/benchmarks.json")
            ?? throw new InvalidOperationException("seed/benchmarks.json is not embedded in the build.");
        using var reader = new StreamReader(stream);
        return BenchmarkCatalogue.Parse(reader.ReadToEnd(), movements);
    }
}
