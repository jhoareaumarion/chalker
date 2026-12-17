using Chalker.Web.Data;
using Chalker.Web.Data.Sharing;
using Microsoft.EntityFrameworkCore;

namespace Chalker.Web.Operations;

/// <summary>
/// <c>migrate</c>: applies pending migrations, inserts the seeded movements that are missing, and exits. Run by the init container before the web
/// container starts; the web process never changes the schema. Any failure ends with exit code 1,
/// so the new pod never starts and the previous release keeps serving.
/// </summary>
internal static class MigrateCommand
{
    public static async Task<int> Run(IConfiguration config, ILogger logger)
    {
        try
        {
            var catalogue = MovementSeed.LoadCatalogue();
            var skills = SkillSeed.LoadCatalogue();
            BenchmarkSeed.LoadCatalogue(catalogue); // ADR 0047: a bad file stops the release here too.
            var database = DatabaseSettings.Load(config);
            var options = new DbContextOptionsBuilder<ChalkerDbContext>().UseNpgsql(database.ConnectionString).Options;
            await using var db = new ChalkerDbContext(options);

            var pending = (await db.Database.GetPendingMigrationsAsync()).ToList();
            logger.LogInformation("Applying {Count} pending migration(s): {Migrations}", pending.Count, string.Join(", ", pending));
            await db.Database.MigrateAsync();
            var seeded = await MovementSeed.Apply(db, catalogue, DateTimeOffset.UtcNow);
            logger.LogInformation("Inserted {Count} seeded movement(s)", seeded.Inserted);
            logger.LogInformation("Completed {Count} movement(s) added by athletes that the seed now holds", seeded.Completed);
            foreach (var name in seeded.Mismatched)
            {
                // ADR 0040: records may hang on the lift flag, so the operator decides.
                logger.LogWarning("Movement {Name} is in the seed with another lift flag than the one it was added with: left as it is", name);
            }

            // A skill removed from the tree keeps its achievements, which are not shown (#29).
            var keys = skills.All.Select(s => s.Key).ToList();
            var unknown = await UnknownSkillAchievements.Count(db, keys);
            logger.LogInformation("{Count} achievement(s) refer to a skill that is not in the tree", unknown);
            logger.LogInformation("Database is up to date");
            return 0;
        }
#pragma warning disable CA1031 // Any failure must end the init container with a non-zero code.
        catch (Exception e)
#pragma warning restore CA1031
        {
            logger.LogCritical("Migration failed: {Error}", e.Message);
            return 1;
        }
    }
}
