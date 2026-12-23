import type { Decimal } from "../../src/rules/decimal";
import type { PrAttemptDismissal } from "../../src/rules/pr-attempt-dismissal";
import { liftPrsToAttemptBest, prsToAttemptOf, prToAttemptGain } from "../../src/rules/prs-to-attempt";
import { REP_MAX_RECORD_REP_CHOICES, type RepMaxRecord } from "../../src/rules/rep-max-record";
import type { Session } from "../../src/rules/session";
import { compare } from "../comparison/compare";
import { movement, movementCatalogue, record, session, set, strength } from "../comparison/made-up";

interface Data {
  sessions: Session[];
  records: RepMaxRecord[];
  /** Null for every lift of the seed. */
  lifts: Record<string, boolean> | null;
  today: string;
  dismissed: PrAttemptDismissal[];
}

const everyLift = Object.fromEntries(
  movementCatalogue.all.filter((m) => m.isLift).map((m) => [movement(m.name).id, m.drop]),
);

compare("prs-to-attempt", (input: Data | { reps: number; loads: Decimal[]; today: string }) => {
  if ("loads" in input) {
    const light = REP_MAX_RECORD_REP_CHOICES.map((n) => record("Back squat", n, 1, "2026-06-01"));
    return input.loads.map((load) => {
      const done = session(input.today, [strength([set("Back squat", input.reps, load.toString())])]);
      return prsToAttemptOf([done], light, { [movement("Back squat").id]: false }, input.today, []).flatMap((lift) =>
        lift.attempts.map((a) => a.estimateKg),
      );
    });
  }

  const { sessions, records, lifts, today, dismissed } = input;
  return prsToAttemptOf(sessions, records, lifts ?? everyLift, today, dismissed).map((lift) => ({
    liftId: lift.liftId,
    attempts: lift.attempts.map((attempt) => ({ attempt, gain: prToAttemptGain(attempt) })),
    best: liftPrsToAttemptBest(lift).reps,
  }));
});
