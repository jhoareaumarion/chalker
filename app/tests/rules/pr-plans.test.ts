import { describe, expect, it } from "vitest";
import type { Decimal } from "../../src/rules/decimal";
import { frenchDay, frenchNumber } from "../../src/rules/french";
import { liftStartOf } from "../../src/rules/lift-start";
import { type PrPlan, prPlanLiftChanged, prPlanOf, prPlanParts, prPlanTilesOf } from "../../src/rules/pr-plan";
import { type LiftTile, type PrRenfoData, prRenfoAccepts, prRenfoFamilies } from "../../src/rules/pr-renfo";
import type { RepMaxRecord } from "../../src/rules/rep-max-record";
import type { StrengthSet } from "../../src/rules/session";
import type { Sex } from "../../src/rules/sex";
import { compare } from "../comparison/compare";
import { movement, movementCatalogue, movements, newId, record, set, strength } from "../comparison/made-up";

const today = "2026-12-14";
const all = [...movements.values()];

const dataOf = (records: readonly RepMaxRecord[], sex: Sex | null = null): PrRenfoData => ({
  catalogue: movementCatalogue,
  movements: all,
  records,
  today,
  sex,
});

const kg = (load: Decimal) => frenchNumber(load, "0.##");

function lineText({ line }: LiftTile): string {
  const [load, share] = [kg(line.loadKg), line.sharePercent];
  switch (line.from) {
    case "start":
      return `Renfo.Max.Start|${load}|${share}`;
    case "lift":
      return `Renfo.Max.Lift|${load}|${line.lift}|${share}`;
    case "record":
      return `Renfo.Max|${load}|${frenchDay(line.performedOn, "d MMM yyyy")}|${share}`;
    case "reps":
      return `Renfo.Max.Own|${load}|${line.reps}|${share}`;
  }
}

type Input =
  | { rule: "parts"; records: RepMaxRecord[]; warmups: boolean; picks: { movementId: string; reps: number }[] }
  | { rule: "tiles"; records: RepMaxRecord[]; sex: Sex | null };

compare("pr-plans", (input: Input) => {
  if (input.rule === "tiles") {
    return prRenfoFamilies(dataOf(input.records, input.sex)).flatMap(({ tiles }) =>
      tiles.map((t) => ({
        lift: t.seed.name,
        sign: t.note.sign,
        text:
          t.note.reps === 1
            ? `Renfo.Tag.Kg|${kg(t.note.loadKg)}`
            : `Session.Tile.PrReps|${kg(t.note.loadKg)}|${t.note.reps}`,
        line: lineText(t),
      })),
    );
  }
  const plan = prPlanOf(dataOf(input.records), input.picks, newId);
  if (!plan) throw new Error("The choice is refused");
  return {
    picks: plan.picks.map(({ reps, beat, capMinutes }) => ({ reps, beat, capMinutes })),
    parts: prPlanParts(plan.picks, input.warmups).map(({ type, firstPrSearch, lifts, forceCapMin, sets }) => ({
      type,
      firstPrSearch,
      lifts,
      forceCapMin,
      sets,
    })),
  };
});

// PrSessionTests.cs: what the page reads from its address and the database.

const ids = (...names: string[]) => names.map((name) => movement(name).id);

const plan = (records: readonly RepMaxRecord[], ...asked: [lift: string, reps: number][]): PrPlan | null =>
  prPlanOf(
    dataOf(records),
    asked.map(([lift, reps]) => ({ movementId: movement(lift).id, reps })),
    newId,
  );

const some = [record("Back squat", 1, 105, today)];

describe("the choice of a PR session", () => {
  it("keeps the order of the lifts, and names those that interfere", () => {
    const three = plan(some, ["Back squat", 1], ["Front squat", 1], ["Deadlift", 1]);
    expect(three?.picks.map((p) => p.lift.name)).toEqual(["Back squat", "Front squat", "Deadlift"]);
    expect(three?.pairs.map((p) => [p.first.lift.name, p.second.lift.name, p.interference.level])).toEqual([
      ["Back squat", "Front squat", "strong"],
      ["Back squat", "Deadlift", "moderate"],
      ["Front squat", "Deadlift", "moderate"],
    ]);
    expect(plan(some, ["Back squat", 1], ["Bench press", 3])?.pairs).toEqual([]);
  });

  it("refuses anything else than 1 to 3 different lifts at a rep count they allow", () => {
    expect(plan(some)).toBeNull();
    expect(plan(some, ["Back squat", 2])).toBeNull();
    expect(plan(some, ["Snatch", 3])).toBeNull();
    expect(plan(some, ["Back squat", 1], ["Back squat", 3])).toBeNull();
    expect(plan(some, ["Pull-up", 1])).toBeNull();
    expect(plan(some, ["Back squat", 1], ["Pull-up", 1])).toBeNull();
    expect(plan(some, ["Back squat", 1], ["Snatch", 1], ["Deadlift", 1], ["Clean", 1])).toBeNull();
    expect(prPlanOf(dataOf(some), [{ movementId: "unknown", reps: 1 }], newId)).toBeNull();
    const added = all.map((m) => (m.name === "Back squat" ? { ...m, createdByAthleteId: "someone" } : m));
    const asked = [{ movementId: movement("Back squat").id, reps: 1 }];
    expect(prPlanOf({ ...dataOf(some), movements: added }, asked, newId)).toBeNull();
  });
});

describe("a lift of a PR session whose sets changed", () => {
  const picks = plan(some, ["Back squat", 1], ["Deadlift", 1])?.picks ?? [];
  const changed = (sets: readonly StrengthSet[], flagged = true) =>
    prPlanLiftChanged(picks, { ...strength(sets), sets: strength(sets).sets.toReversed() }, flagged);

  it("tells its sets in their order, against the same 1RM", () => {
    const pick = changed([
      set("Back squat", 5, "52.5", { isWarmup: true }),
      set("Back squat", 1, 100),
      set("Back squat", 1, 110),
    ]);
    expect(pick?.attempt.sets.map((s) => [s.kind, s.loadKg.toString()])).toEqual([
      ["warmup", "52.5"],
      ["attempt", "100"],
      ["target", "110"],
    ]);
    const [first] = prPlanTilesOf(pick ?? { attempt: picks[0]?.attempt ?? never() });
    expect(first?.kind === "warmup" && first.effort).toMatchObject({ percent: 50, basis: "max" });
  });

  it("reads the warm-up from the loads without the feature", () => {
    expect(changed([set("Back squat", 5, 60), set("Back squat", 1, 110)], false)?.attempt.sets[0]?.kind).toBe("warmup");
  });

  it("refuses another lift, two lifts, or no set", () => {
    expect(changed([set("Bench press", 1, 60)])).toBeNull();
    expect(changed([set("Back squat", 1, 60), set("Deadlift", 1, 60)])).toBeNull();
    expect(changed([])).toBeNull();
  });
});

function never(): never {
  throw new Error("No lift");
}

describe("the picker of a Renfo for a lift", () => {
  it("groups the lifts by family, with those that each interferes with", () => {
    const families = prRenfoFamilies(dataOf(some));
    expect(families.map((f) => f.family)).toEqual(["squat", "deadlift", "press", "clean", "snatch"]);
    const squat = families[0]?.tiles[0];
    const levels = (level: string) =>
      squat?.interferences.filter((i) => i.interference.level === level).map((i) => movements.get(i.movementId)?.name);
    expect(squat?.movement.name).toBe("Back squat");
    expect(levels("strong")).toContain("Front squat");
    expect(levels("moderate")).toContain("Deadlift");
    expect(squat?.interferences.map((i) => i.movementId)).not.toContain(squat?.movement.id);
    expect(squat?.max).toEqual(liftStartOf(movement("Back squat"), all, some, movementCatalogue, today, null));
  });

  it("leaves out a family without a lift", () => {
    const families = prRenfoFamilies({ ...dataOf([]), movements: [movement("Snatch"), movement("Pull-up")] });
    expect(families.map((f) => [f.family, f.tiles.map((t) => t.seed.name)])).toEqual([["snatch", ["Snatch"]]]);
  });

  it("accepts one or two different lifts of the picker", () => {
    const accepts = (...names: string[]) => prRenfoAccepts(dataOf([]), ids(...names));
    expect(accepts("Back squat")).toBe(true);
    expect(accepts("Deadlift", "Back squat")).toBe(true);
    expect(accepts()).toBe(false);
    expect(accepts("Back squat", "Back squat")).toBe(false);
    expect(accepts("Back squat", "Deadlift", "Bench press")).toBe(false);
    expect(accepts("Romanian deadlift")).toBe(false);
    expect(accepts("Back squat", "Pull-up")).toBe(false);
  });
});
