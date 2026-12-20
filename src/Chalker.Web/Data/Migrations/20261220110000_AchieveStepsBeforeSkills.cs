using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Chalker.Web.Data.Migrations;

/// <summary>
/// Half wall walk and Assisted pistol squat joined the tree as the step before Wall walk and Pistol squat (#793): an
/// athlete who had achieved the skill has achieved its step, at the same date. The goals are those of the tree when this
/// was written. A skill only started gives nothing. No change to the model, hence no designer file.
/// </summary>
[DbContext(typeof(ChalkerDbContext))]
[Migration("20261220110000_AchieveStepsBeforeSkills")]
public partial class AchieveStepsBeforeSkills : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder) =>
        migrationBuilder.Sql("""
            insert into skill_achievements (id, athlete_id, skill_key, level, achieved_on, created_at, updated_at)
            select uuidv7(), a.athlete_id, s.step, s.step_goal, a.achieved_on, now(), now()
            from skill_achievements a
            join (values ('wall-walk', 3, 'half-wall-walk', 5), ('pistol-squat', 3, 'assisted-pistol-squat', 5))
                as s (skill, goal, step, step_goal) on s.skill = a.skill_key and a.level >= s.goal
            on conflict (athlete_id, skill_key) do nothing;
            """);

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        // The rows stay: a version without these skills ignores them, and an athlete may have changed them since.
    }
}
