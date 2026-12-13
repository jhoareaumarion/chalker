using Chalker.Domain;

namespace Chalker.Web.Data;

/// <summary>The embedded <c>seed/skills.json</c>. The tree is held in memory and never copied to the database (ADR 0007).</summary>
internal static class SkillSeed
{
    /// <summary>Reads and validates the embedded seed file; throws <see cref="InvalidCatalogueException"/> when it breaks a rule.</summary>
    public static SkillCatalogue LoadCatalogue()
    {
        using var stream = typeof(SkillSeed).Assembly.GetManifestResourceStream("seed/skills.json")
            ?? throw new InvalidOperationException("seed/skills.json is not embedded in the build.");
        using var reader = new StreamReader(stream);
        return SkillCatalogue.Parse(reader.ReadToEnd(), MovementSeed.LoadCatalogue());
    }
}
