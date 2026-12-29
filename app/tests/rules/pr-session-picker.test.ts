import { describe, expect, it } from "vitest";
import { planStepsPrLength } from "../../src/rules/plan-steps";
import { prSessionFamilies } from "../../src/rules/pr-session";
import type { StepsPart } from "../../src/rules/session-steps";
import { movement, movementCatalogue, movements, record } from "../comparison/made-up";

// What the site works out in its page models (Prs/Session.cshtml.cs, Sessions/PrPlan.cshtml.cs): they read the database,
// so the comparison cannot call them.

const today = "2026-12-14";
const all = [...movements.values()];

const tileOf = (name: string, records = [record("Back squat", 1, 120, "2026-11-14")]) =>
  prSessionFamilies(all, records, movementCatalogue, [], today)
    .flatMap((f) => f.tiles)
    .find((t) => t.movement.name === name);

describe("the tiles of the picker of a PR session", () => {
  it("say the PR of the lowest rep count that has one, else an estimate, else nothing", () => {
    const squat = tileOf("Back squat");
    expect([squat?.note.reps, squat?.note.beat.kind]).toEqual([1, "pr"]);
    expect(tileOf("Deadlift")?.note.beat.kind).toBe("estimate");
    expect(tileOf("Back squat", [])?.note.beat.kind).toBe("none");
  });

  it("offer the rep counts of each lift and say which lifts hinder it, never itself", () => {
    const squat = tileOf("Back squat");
    expect(squat?.options.map((o) => o.reps)).toEqual([1, 3, 5]);
    expect(squat?.interferences.length).toBeGreaterThan(0);
    expect(squat?.interferences.map((i) => i.movementId)).not.toContain(movement("Back squat").id);
  });
});

describe("how long a PR session takes", () => {
  // Only what the length reads of a part.
  const part = (type: string, duration: string, lift: string) =>
    ({ type, duration, blocks: [{ lift: { id: lift } }] }) as unknown as StepsPart;

  it("adds the caps of its parts", () => {
    expect(planStepsPrLength([part("strength", "15", "a"), part("strength", "20", "b")])).toEqual({
      lifts: 2,
      minutes: 35,
    });
  });

  it("counts the warm-up, until it is removed or is no longer one", () => {
    const warmup = { type: "accessory", warm: true, duration: "", blocks: [] } as unknown as StepsPart;
    const squat = part("strength", "20", "a");
    expect(planStepsPrLength([warmup, squat])).toEqual({ lifts: 1, minutes: 30 });
    expect(planStepsPrLength([squat])).toEqual({ lifts: 1, minutes: 20 });
    expect(planStepsPrLength([{ ...warmup, warm: false }, squat])).toBeNull();
    expect(planStepsPrLength([warmup])).toBeNull();
  });

  it("says nothing once a part is not a Force, or with no lift", () => {
    expect(planStepsPrLength([part("strength", "15", "a"), part("amrap", "10", "b")])).toBeNull();
    expect(planStepsPrLength([])).toBeNull();
  });
});
