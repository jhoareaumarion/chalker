import { beatOf } from "../../src/rules/pr-beat";
import { REP_MAX_RECORD_REP_CHOICES, type RepMaxRecord } from "../../src/rules/rep-max-record";
import { compare } from "../comparison/compare";
import { movementCatalogue, movements } from "../comparison/made-up";

const lifts = [...movements.values()].filter((m) => m.isLift);

compare("pr-beats", ({ liftId, records, today }: { liftId: string; records: RepMaxRecord[]; today: string }) =>
  lifts
    .filter((lift) => lift.id === liftId)
    .flatMap((lift) =>
      REP_MAX_RECORD_REP_CHOICES.map((reps) => beatOf(lift, reps, lifts, records, movementCatalogue, today)),
    ),
);
