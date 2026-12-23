import { liftStartBase, liftStartMaxIsRecord, liftStartOf } from "../../src/rules/lift-start";
import type { RepMaxRecord } from "../../src/rules/rep-max-record";
import type { Sex } from "../../src/rules/sex";
import { compare } from "../comparison/compare";
import { movementCatalogue, movements } from "../comparison/made-up";

const lifts = [...movements.values()].filter((m) => m.isLift);

compare("lift-starts", ({ sex, records }: { sex: Sex | null; records: RepMaxRecord[] }) =>
  lifts.map((lift) => {
    const max = liftStartOf(lift, lifts, records, movementCatalogue, "2026-12-12", sex);
    return { base: liftStartBase(lift.nameKey, sex), start: max && { max, isRecord: liftStartMaxIsRecord(max) } };
  }),
);
