import { describe, expect, it } from "vitest";
import { Decimal } from "../../src/rules/decimal";
import type { Movement } from "../../src/rules/movement";
import { movementCatalogueFind } from "../../src/rules/movement-catalogue";
import {
  prAttemptGain,
  prAttemptPlanSets,
  prAttemptsFor,
  prAttemptsLowerings,
  prAttemptsTargetOf,
  prAttemptsWith,
} from "../../src/rules/pr-attempts-rules";
import type { RepMaxRecord } from "../../src/rules/rep-max-record";
import { compare } from "../comparison/compare";
import { movementCatalogue, movements, newId, record } from "../comparison/made-up";

interface Change {
  flagged: boolean;
  sets: { reps: number; loadKg: Decimal; warmup: boolean }[];
}

type Input =
  | { liftId: string; reps: number; records: RepMaxRecord[]; changes: Change[] }
  | { liftId: string; fromId: string; reps: number; loads: Decimal[]; on: string }
  | { prs: Decimal[] };

const lifts = [...movements.values()].filter((m) => m.isLift);

function find(id: string) {
  const lift = movements.get(id);
  const seed = lift && movementCatalogueFind(movementCatalogue, lift.nameKey);
  if (!lift || !seed) throw new Error(`${id} is not a lift of the seed`);
  return { lift, seed };
}

const attemptOf = (lift: Movement, reps: number, records: readonly RepMaxRecord[]) =>
  prAttemptsFor(lift, find(lift.id).seed, reps, lifts, records, movementCatalogue, "2026-12-12", newId);

compare("pr-attempts", (input: Input) => {
  if ("prs" in input) return input.prs.map(prAttemptsTargetOf);
  const { lift, seed } = find(input.liftId);
  if ("loads" in input) {
    const from = find(input.fromId).lift.name;
    return input.loads.map((load) =>
      attemptOf(lift, input.reps, [record(from, input.reps, load.toString(), input.on)]).sets.map((s) => s.loadKg),
    );
  }

  const attempt = attemptOf(lift, input.reps, input.records);
  const planSets = prAttemptPlanSets(attempt);
  const same = planSets.map(({ reps, loadKg, kind }) => ({ reps, loadKg, warmup: kind === "warmup" }));
  const changes = [{ flagged: true, sets: same }, { flagged: false, sets: same }, ...input.changes];
  return {
    proposed: { attempt, planSets, gain: prAttemptGain(attempt) },
    changed: changes.map((change) => {
      const changed = prAttemptsWith(attempt, seed, change.sets, change.flagged);
      const { sets, referenceKg, targetKg } = changed;
      return { sets, referenceKg, targetKg, gain: prAttemptGain(changed) };
    }),
  };
});

// `lowerings` of run.js, copied: the page cannot be called from a test.
const lowerings = (load: number, bar: number) =>
  [
    { factor: 0.975, percent: 2.5 },
    { factor: 0.95, percent: 5 },
  ]
    .map(({ factor, percent }) => ({ load: Math.max(bar, Math.round((load * factor) / 2.5) * 2.5), percent }))
    .filter((option, n, all) => option.load < load && all.findIndex((other) => other.load === option.load) === n);

describe("the loads to lower a failed attempt to", () => {
  it("are 2.5 % then 5 % less, to 2.5 kg", () => {
    expect(prAttemptsLowerings(Decimal.of(100), Decimal.of(20))).toStrictEqual([
      { loadKg: Decimal.of("97.5"), percent: Decimal.of("2.5") },
      { loadKg: Decimal.of(95), percent: Decimal.of(5) },
    ]);
  });

  it("are lighter than the load, each once, and never under the bar", () => {
    expect(prAttemptsLowerings(Decimal.of(20), Decimal.of(20))).toStrictEqual([]);
    expect(prAttemptsLowerings(Decimal.of("22.5"), Decimal.of(20))).toStrictEqual([]);
    expect(prAttemptsLowerings(Decimal.of(21), Decimal.of(20))).toStrictEqual([
      { loadKg: Decimal.of(20), percent: Decimal.of("2.5") },
    ]);
  });

  it("are those of the run of the site, at every load to a tenth of a kilogram", () => {
    for (const bar of [15, 20]) {
      for (let tenths = 0; tenths <= 5000; tenths++) {
        const ours = prAttemptsLowerings(Decimal.of(tenths).dividedBy(10), Decimal.of(bar));
        const told = ours.map((o) => ({ load: Number(o.loadKg.toString()), percent: Number(o.percent.toString()) }));
        expect(told, `${tenths / 10} kg`).toStrictEqual(lowerings(tenths / 10, bar));
      }
    }
  });
});
