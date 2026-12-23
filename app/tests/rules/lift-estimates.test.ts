import type { Decimal } from "../../src/rules/decimal";
import { liftEstimatesOf, liftEstimatesRound } from "../../src/rules/lift-estimates-rules";
import type { Movement } from "../../src/rules/movement";
import { REP_MAX_RECORD_REP_CHOICES, type RepMaxRecord } from "../../src/rules/rep-max-record";
import { compare } from "../comparison/compare";
import { movementCatalogue, movements, record } from "../comparison/made-up";

type Input =
  | { liftIds: string[]; others: Movement[]; records: RepMaxRecord[] }
  | { liftId: string; fromId: string; reps: number; loads: Decimal[]; on: string }
  | { loads: Decimal[] };

const TODAY = "2026-12-12";
const seeded = [...movements.values()].filter((m) => m.isLift);

compare("lift-estimates", (input: Input) => {
  if ("liftIds" in input) return estimates(input.liftIds, [...seeded, ...input.others], input.records);
  if (!("liftId" in input)) return input.loads.map(liftEstimatesRound);
  const from = movements.get(input.fromId)?.name ?? "";
  return input.loads.map((load) =>
    estimates([input.liftId], seeded, [record(from, input.reps, load.toString(), input.on)]),
  );
});

const estimates = (liftIds: readonly string[], lifts: readonly Movement[], records: readonly RepMaxRecord[]) =>
  liftIds.map((id) =>
    REP_MAX_RECORD_REP_CHOICES.map((reps) => {
      const lift = lifts.find((l) => l.id === id);
      const estimate = lift && liftEstimatesOf(lift, reps, lifts, records, movementCatalogue, TODAY);
      if (!estimate) return null;
      const { from, ...rest } = estimate;
      return { ...rest, fromId: from.id };
    }),
  );
