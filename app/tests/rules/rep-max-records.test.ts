import type { RepMaxRecord } from "../../src/rules/rep-max-record";
import { repMaxInputValidate, repMaxRecordCorrect, repMaxRecordCreate } from "../../src/rules/rep-max-record-rules";
import { compare } from "../comparison/compare";
import { newId } from "../comparison/made-up";

interface Input {
  reps: number | null;
  load: string | null;
  performedOn: string | null;
  note: string | null;
  today: string;
  now: string;
  sessionId: string;
  record: RepMaxRecord;
}

compare("rep-max-records", ({ reps, load, performedOn, note, today, now, sessionId, record }: Input) => {
  const { value, errors } = repMaxInputValidate(reps, load, performedOn, note, today);
  if (!value) return { value, errors, created: [], corrected: null };
  return {
    value,
    errors,
    created: [
      repMaxRecordCreate(record.movementId, value, now, null, false, newId),
      repMaxRecordCreate(record.movementId, value, now, sessionId, true, newId),
      repMaxRecordCreate(record.movementId, value, now, sessionId, false, newId),
    ],
    corrected: repMaxRecordCorrect(record, value, now),
  };
});
