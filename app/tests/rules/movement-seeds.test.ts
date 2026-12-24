import { describe, expect, it } from "vitest";
import aliasesFile from "../../../seed/movement-aliases.json?raw";
import type { Movement } from "../../src/rules/movement";
import { movementAliasesParse } from "../../src/rules/movement-aliases";
import { movementSeedApply, movementSeedTargets } from "../../src/rules/movement-seed";
import { compare } from "../comparison/compare";
import { CREATED, movementCatalogue, movement as seeded } from "../comparison/made-up";

const aliases = movementAliasesParse(aliasesFile, new Set(movementCatalogue.all.map((m) => m.name)));
const target = movementSeedTargets(movementCatalogue, aliases);

compare("movement-seeds", ({ name }: { name: string }) => ({ movement: target(name)?.name ?? null }));

const now = "2026-12-24T08:00:00.000Z";
const own = (id: string, name: string, isLift = false, createdAt = CREATED): Movement => ({
  id,
  name,
  nameKey: name.toLowerCase(),
  isLift,
  createdByAthleteId: "athlete",
  createdAt,
  completedAt: null,
  completionNotifiedAt: null,
  completionSeenAt: null,
});
const apply = (...movements: Movement[]) => movementSeedApply(movements, movementCatalogue, aliases, now);

describe("The movements of the database and those of the seed", () => {
  // MovementCompletionTests.cs and SeedCompletesMovementTests.cs.
  it("one added by the athlete is completed, its name as typed", () => {
    const added = own("a", "front SQUAT", true);
    const { changed, merged, missing } = apply(added);
    expect(changed).toStrictEqual([{ ...added, completedAt: now }]);
    expect(merged).toStrictEqual([]);
    expect(missing.some((m) => m.name === "Front squat")).toBe(false);
    expect(missing.length).toBe(movementCatalogue.all.length - 1);
  });

  it("one that is completed or of the seed is left", () => {
    expect(apply({ ...own("a", "Front squat", true), completedAt: CREATED }, seeded("Burpee")).changed).toStrictEqual(
      [],
    );
  });

  it("a lift and another movement are never the same one", () => {
    const result = apply(own("a", "Thruster"), own("b", "squat arrière"), own("c", "Tractions", true));
    expect([result.changed, result.merged]).toStrictEqual([[], []]);
  });

  it("one the seed does not hold is left", () => {
    const result = apply(own("a", "Tirage du mercredi"), own("b", "PU"));
    expect([result.changed, result.merged]).toStrictEqual([[], []]);
  });

  it("one added by another name of a movement that is not there takes its name", () => {
    const { changed, missing } = apply(own("a", "Tractions"));
    expect(changed).toStrictEqual([
      { ...own("a", "Tractions"), name: "Pull-up", nameKey: "pull-up", completedAt: now },
    ]);
    expect(missing.some((m) => m.name === "Pull-up")).toBe(false);
  });

  it("is merged into the movement that has the name", () => {
    const pullUp = seeded("Pull-up");
    expect(apply(own("a", "Tractions"), pullUp, own("b", "pull up")).merged).toStrictEqual([
      { from: "a", into: pullUp.id },
      { from: "b", into: pullUp.id },
    ]);
    const added = own("c", "Pull-up");
    const both = apply(own("a", "Tractions"), added);
    expect(both.merged).toStrictEqual([{ from: "a", into: "c" }]);
    expect(both.changed).toStrictEqual([{ ...added, completedAt: now }]);
    const lift = own("c", "Pull-up", true);
    expect(apply(own("a", "Tractions"), lift).merged).toStrictEqual([]);
  });

  it("of several that are one, the former movement of the seed stays, then the oldest", () => {
    const later = own("a", "Tractions", false, "2026-03-01T08:00:00.000Z");
    const older = own("c", "Traction", false, "2026-02-01T08:00:00.000Z");
    expect(apply(later, older).merged).toStrictEqual([{ from: "a", into: "c" }]);
    expect(apply(later, { ...older, createdAt: later.createdAt }).merged).toStrictEqual([{ from: "c", into: "a" }]);
    const former = { ...own("z", "pull up", false, "2026-04-01T08:00:00.000Z"), createdByAthleteId: null };
    const result = apply(later, older, former);
    expect(result.merged).toStrictEqual([
      { from: "c", into: "z" },
      { from: "a", into: "z" },
    ]);
    expect(result.changed).toStrictEqual([{ ...former, name: "Pull-up", nameKey: "pull-up" }]);
  });
});
