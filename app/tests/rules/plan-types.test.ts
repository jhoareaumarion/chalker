import { expect, it } from "vitest";
import { Decimal } from "../../src/rules/decimal";
import { movementKeyOf } from "../../src/rules/movement";
import { planTypesWhy } from "../../src/rules/plan-types";
import { type Skill, skillCatalogueGet } from "../../src/rules/skill-catalogue";
import { movementCatalogue, skillCatalogue } from "../comparison/made-up";

// `Why` of PlanTypes.cshtml.cs, by its branches: its page needs a database, so the C# does not write its cases.

const ringRow = skillCatalogueGet(skillCatalogue, "ring-row");

/** A skill that these movements build towards. */
const builtBy = (...movements: string[]): Skill => ({
  ...ringRow,
  supportedBy: movements.map((movement) => ({
    movement,
    level: "principal",
    evidence: "training",
    fallback: false,
  })),
});

const maxes = (...lifts: string[]) => Object.fromEntries(lifts.map((l) => [movementKeyOf(l), Decimal.of(5)]));

it("transfer comes first, whatever the 1RMs", () => {
  expect(planTypesWhy(ringRow, "inProgress", "transfer", false, {}, movementCatalogue)).toEqual({ why: "transfer" });
  expect(planTypesWhy(ringRow, "inProgress", "transfer", true, {}, movementCatalogue)).toEqual({ why: "transfer" });
});

it.each([
  // A lift, then the reference of a barbell movement and that of a bell, the first without a 1RM.
  [["Deadlift", "Pendlay row"], [], { why: "noMax", lift: "Deadlift" }],
  [["Deadlift", "Pendlay row"], ["Deadlift"], { why: "noMax", lift: "Bench press" }],
  [["DB Goblet squat"], [], { why: "noMax", lift: "Front squat" }],
  [["DB Goblet squat"], ["Front squat"], { why: "nothingHeavy" }],
  // A power, an isolation and a held movement are never loaded heavy, and one without a reference has no load.
  [["Hang power clean"], [], { why: "nothingHeavy" }],
  [["Bicep curl"], [], { why: "nothingHeavy" }],
  [["Farmer carry", "Overhead hold"], [], { why: "nothingHeavy" }],
  [["KB Bottom-up press"], [], { why: "nothingHeavy" }],
  [["KB Bottom-up press", "Bench press"], [], { why: "noMax", lift: "Bench press" }],
])("strength cannot be chosen with %s and the 1RMs of %s", (movements, lifts, expected) => {
  expect(planTypesWhy(builtBy(...movements), "available", "base", false, maxes(...lifts), movementCatalogue)).toEqual(
    expected,
  );
});

it.each([
  ["available", "strength", 10, { why: "notDone" }],
  ["firstRep", "strength", 5, { why: "shortGoal" }],
  ["inProgress", "strength", 5, { why: "shortGoal" }],
  ["achieved", "base", 10, { why: "achieved" }],
  ["firstRep", "base", 6, { why: "longGoal", goal: 6 }],
  ["inProgress", "base", 10, { why: "longGoal", goal: 10 }],
  ["inProgress", "base", 5, { why: "endurance" }],
  ["available", "base", 10, { why: "endurance" }],
] as const)("a skill %s, proposed in %s, with a goal of %s", (state, proposed, goal, expected) => {
  const skill = { ...ringRow, levels: [1, goal] };
  expect(planTypesWhy(skill, state, proposed, true, {}, movementCatalogue)).toEqual(expected);
});
