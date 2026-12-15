using System.Globalization;
using System.Text.RegularExpressions;
using Chalker.Domain;
using Chalker.Web.FigurePictograms;
using Chalker.Web.Tests.Infrastructure;
using Microsoft.Extensions.DependencyInjection;

namespace Chalker.Web.Tests;

// #276
public partial class FigurePictogramTests(PostgresServer postgres) : IAsyncLifetime
{
    private const double Tolerance = 0.15; // coordinates are rounded to a tenth

    private static readonly Dictionary<string, double[]> Lengths = new(StringComparer.Ordinal)
    {
        ["neck"] = [2.0],
        ["torso"] = [10.5],
        ["girdle"] = [10.5],
        ["arm"] = [6.5, 6.5],
        ["leg"] = [8.8, 8.8],
    };

    private readonly ChalkerFactory _app = new(postgres);

    public ValueTask InitializeAsync() => _app.InitializeAsync();

    public ValueTask DisposeAsync() => _app.DisposeAsync();

    [Fact]
    public void Every_seeded_movement_skill_and_family_has_a_figure()
    {
        var movements = _app.Services.GetRequiredService<MovementCatalogue>();
        var skills = _app.Services.GetRequiredService<SkillCatalogue>();

        Assert.All(movements.All, m => Assert.True(FigurePictogram.Seeded(m.Name) is not null, m.Name));
        Assert.All(skills.All, s => Assert.True(FigurePictogram.Skill(s.Key) is not null, s.Key));
        Assert.All(skills.Skillsets, f => Assert.True(FigurePictogram.Skillset(f.Key) is not null, f.Key));
        Assert.NotNull(FigurePictogram.Neutral);
    }

    [Fact]
    public void Every_figure_has_the_limbs_of_the_one_skeleton()
    {
        var symbols = Symbol().Matches(Sprite("docs", "ui-design", "design-system", "assets", "figure-pictograms.svg"));
        Assert.NotEmpty(symbols);

        Assert.All(symbols, symbol =>
        {
            var (id, drawing) = (symbol.Groups["id"].Value, symbol.Groups["drawing"].Value);
            Assert.True(drawing.Contains("data-part=\"head\"", StringComparison.Ordinal), $"{id} has no head");
            Assert.True(drawing.Contains("data-part=\"torso\"", StringComparison.Ordinal), $"{id} has no torso");

            foreach (Match limb in Limb().Matches(drawing))
            {
                var part = limb.Groups["part"].Value;
                var points = Point().Matches(limb.Groups["d"].Value)
                    .Select(p => (X: Number(p.Groups["x"].Value), Y: Number(p.Groups["y"].Value)))
                    .ToArray();
                var lengths = Lengths[part];
                Assert.True(points.Length == lengths.Length + 1, $"{id}: {part} has {points.Length} points");

                for (var i = 0; i < lengths.Length; i++)
                {
                    var length = double.Hypot(points[i + 1].X - points[i].X, points[i + 1].Y - points[i].Y);
                    Assert.True(length <= lengths[i] + Tolerance, $"{id}: segment {i + 1} of a {part} is {length:0.0}, over {lengths[i]}");
                }
            }
        });
    }

    [Fact]
    public void The_app_serves_the_sprite_of_the_design_system() =>
        Assert.Equal(
            Sprite("docs", "ui-design", "design-system", "assets", "figure-pictograms.svg"),
            Sprite("src", "Chalker.Web", "FigurePictograms", "figure-pictograms.svg"));

    private static string Sprite(params string[] path)
    {
        var root = AppContext.BaseDirectory;
        while (!Directory.Exists(Path.Combine(root, "docs", "ui-design")))
        {
            root = Path.GetDirectoryName(root)!;
        }

        return File.ReadAllText(Path.Combine([root, .. path]));
    }

    private static double Number(string text) => double.Parse(text, CultureInfo.InvariantCulture);

    [GeneratedRegex("""<symbol id="(?<id>[a-z0-9-]+)" viewBox="0 0 48 48">(?<drawing>.*?)</symbol>""")]
    private static partial Regex Symbol();

    [GeneratedRegex("""<path class="lp-limb" d="(?<d>[^"]*)" data-part="(?<part>[a-z]+)"/>""")]
    private static partial Regex Limb();

    [GeneratedRegex("""(?<x>-?[0-9.]+) (?<y>-?[0-9.]+)""")]
    private static partial Regex Point();
}
