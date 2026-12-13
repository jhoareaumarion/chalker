using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Chalker.Web.Data.Migrations;

/// <summary>
/// The level reached on a skill (#15). Every existing row was a full unlock: it gets the goal its skill had when this was
/// written. The column defaults to more than any goal, which reads as a full unlock, so that the release before this
/// one can still add rows while it runs against the new schema (ADR 0003).
/// </summary>
public partial class AddSkillLevels : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<int>(
            name: "level",
            table: "skill_achievements",
            type: "integer",
            nullable: false,
            defaultValue: int.MaxValue);

        // Rows of a skill no longer in the tree keep the default; they are not shown.
        migrationBuilder.Sql("""
            update skill_achievements set level = case
                    when skill_key in ('strict-ring-muscle-up', 'legless-rope-climb') then 1
                    when skill_key in ('bar-muscle-up', 'ring-muscle-up', 'rope-climb') then 2
                    when skill_key in ('strict-pull-up', 'single-leg-box-muscle-up', 'wall-walk', 'strict-handstand-push-up', 'deficit-handstand-push-up', 'pistol-squat', 'triple-under') then 3
                    when skill_key in ('kipping-pull-up', 'single-leg-box-chest-to-bar-pull-up', 'chest-to-bar-pull-up', 'box-muscle-up', 'bar-dip', 'ring-dip', 'kipping-handstand-push-up', 'handstand-walk', 'toes-to-bar') then 5
                    when skill_key in ('single-leg-box-pull-up', 'box-chest-to-bar-pull-up') then 6
                    when skill_key in ('box-pull-up', 'hanging-knee-raise') then 8
                    when skill_key in ('ring-row', 'butterfly-pull-up', 'push-up', 'freestanding-handstand', 'box-knee-raise') then 10
                    when skill_key in ('air-squat', 'double-under') then 20
                    when skill_key in ('wall-handstand-hold') then 30
                    when skill_key in ('single-under') then 50
                    else level
                end;
            """);

        migrationBuilder.AddCheckConstraint(
            name: "ck_skill_achievements_level",
            table: "skill_achievements",
            sql: "level >= 1");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropCheckConstraint(
            name: "ck_skill_achievements_level",
            table: "skill_achievements");

        migrationBuilder.DropColumn(
            name: "level",
            table: "skill_achievements");
    }
}
