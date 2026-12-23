import type { Decimal } from "../../src/rules/decimal";
import { effortFactor, effortZone, oneRepMax, percentOfMax, repsInReserve } from "../../src/rules/one-rep-maxes";
import type { RepMaxRecord } from "../../src/rules/pr-rules";
import { compare } from "../comparison/compare";

/** What this test reads of a session; the types of the app come with the port of the sessions. */
interface Session {
  performedOn: string;
  parts: { type: string; sets?: { movementId: string; reps: number; loadKg: Decimal }[] }[];
}

compare("set-efforts", ({ records, sessions }: { records: RepMaxRecord[]; sessions: Session[] }) =>
  sessions.map((session) =>
    session.parts
      .flatMap((part) => part.sets ?? [])
      .map(({ movementId, reps, loadKg }) => {
        const max = oneRepMax(movementId, records, {}, session.performedOn);
        if (!max) return null;
        const reserve = repsInReserve(reps, loadKg, max.loadKg);
        return {
          percent: percentOfMax(loadKg, max.loadKg),
          repsInReserve: reserve,
          zone: effortZone(reps, loadKg, max.loadKg),
          factor: effortFactor(reserve),
        };
      }),
  ),
);
