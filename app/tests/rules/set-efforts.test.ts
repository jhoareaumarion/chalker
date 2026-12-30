import {
  oneRepMaxesOf,
  setEffortFactor,
  setEffortPercentOfMax,
  setEffortRepsInReserve,
  setEffortZone,
} from "../../src/rules/one-rep-maxes";
import type { RepMaxRecord } from "../../src/rules/rep-max-record";
import type { Session } from "../../src/rules/session";
import { compare } from "../comparison/compare";

compare("set-efforts", ({ records, sessions }: { records: RepMaxRecord[]; sessions: Session[] }) =>
  sessions.map((session) =>
    session.parts
      .flatMap((part) => (part.type === "strength" ? part.sets : []))
      .map(({ movementId, reps, loadKg }) => {
        const max = oneRepMaxesOf(movementId, records, {}, session.performedOn);
        if (!max || !loadKg) return null;
        const reserve = setEffortRepsInReserve(reps, loadKg, max.loadKg);
        return {
          percent: setEffortPercentOfMax(loadKg, max.loadKg),
          repsInReserve: reserve,
          zone: setEffortZone(reps, loadKg, max.loadKg),
          factor: setEffortFactor(reserve),
        };
      }),
  ),
);
