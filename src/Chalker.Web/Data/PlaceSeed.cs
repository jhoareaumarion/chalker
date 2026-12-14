using Chalker.Domain;

namespace Chalker.Web.Data;

/// <summary>The embedded <c>seed/places.json</c>. Places are held in memory and never copied to the database (ADR 0034).</summary>
internal static class PlaceSeed
{
    /// <summary>Reads and validates the embedded seed file; throws <see cref="InvalidCatalogueException"/> when it breaks a rule.</summary>
    public static PlaceCatalogue LoadCatalogue()
    {
        using var stream = typeof(PlaceSeed).Assembly.GetManifestResourceStream("seed/places.json")
            ?? throw new InvalidOperationException("seed/places.json is not embedded in the build.");
        using var reader = new StreamReader(stream);
        return PlaceCatalogue.Parse(reader.ReadToEnd());
    }
}
