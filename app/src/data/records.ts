import { catalogues } from "../catalogues";
import { automaticPrsCreate, automaticPrsDecline, automaticPrsOffers } from "../rules/automatic-prs";
import { addDays, type Day } from "../rules/days";
import { prOffersAddAll } from "../rules/pr-offers";
import { PRS_TO_ATTEMPT_WEEKS_READ } from "../rules/prs-to-attempt";
import { dismissalsToWrite } from "../rules/record-entry";
import {
  type RepMaxError,
  repMaxInputValidate,
  repMaxRecordCorrect,
  repMaxRecordCreate,
} from "../rules/rep-max-record-rules";
import { type Database, remove, save } from "../storage/database";
import { newId } from "../storage/ids";
import { dismissals, records, sessions } from "../storage/tables";
import { theLiftingSessions } from "./lifting";
import { allMovements, allRecords, shared } from "./shared";

// What the athlete writes of their records, one `database.write` for each action.

/** The form of a record as typed. */
export interface RecordValues {
  readonly reps: number | null;
  readonly load: string;
  /** Empty when no day is chosen. */
  readonly date: string;
  readonly note: string;
}

/** The record written, or everything wrong with the form. */
export type RecordWritten =
  | { readonly errors: readonly RepMaxError[] }
  | { readonly errors: null; readonly movementId: string; readonly id: string };

const validate = (values: RecordValues, today: Day) =>
  repMaxInputValidate(values.reps, values.load, values.date || null, values.note, today);

/** A record entered by hand. */
export async function addRecord(
  data: Database,
  liftId: string,
  values: RecordValues,
  today: Day,
): Promise<RecordWritten> {
  const { value, errors } = validate(values, today);
  const known = (await allMovements(data)).get(liftId)?.isLift === true;
  if (!known) return { errors: ["liftRequired", ...errors] };
  if (!value) return { errors };
  const record = repMaxRecordCreate(liftId, value, new Date().toISOString(), null, false, newId);
  await data.write(save(records, record));
  return { errors: null, movementId: liftId, id: record.id };
}

/** Null when the record is not there any more. One made by a session stays linked to it. */
export async function correctRecord(
  data: Database,
  id: string,
  values: RecordValues,
  today: Day,
): Promise<RecordWritten | null> {
  const record = await data.find(records, id);
  if (!record) return null;
  const { value, errors } = validate(values, today);
  if (!value) return { errors };
  await data.write(save(records, repMaxRecordCorrect(record, value, new Date().toISOString())));
  return { errors: null, movementId: record.movementId, id };
}

/** The set that made it is not declined: it may be offered again, as on the site. */
export const deleteRecord = (data: Database, id: string) => data.write(remove(records, id));

/** « Ignorer » a PR to attempt: at one rep count, or at all those of the lift (`reps` null). */
export async function ignoreAttempts(data: Database, liftId: string, reps: number | null, today: Day): Promise<void> {
  const read = {
    records: await allRecords(data),
    movements: [...(await allMovements(data)).values()],
    dismissals: await data.all(dismissals),
    sessions: await data.all(
      sessions,
      "is_planned = 0 and performed_on >= ? and performed_on <= ?",
      addDays(today, -PRS_TO_ATTEMPT_WEEKS_READ * 7),
      today,
    ),
  };
  if (!read.movements.some((m) => m.id === liftId && m.isLift)) return;
  const written = dismissalsToWrite(read, catalogues.movements, today, liftId, reps, new Date().toISOString(), newId);
  if (written.length > 0) await data.write(...written.map((dismissal) => save(dismissals, dismissal)));
}

/**
 * What « PR trouvés » is worked out from: the lifting of every done session, the records and the lifts. Read once until
 * something changes: the board counts the offers too.
 */
export const offersData = shared(async (data: Database) => ({
  sessions: await theLiftingSessions(data),
  records: await allRecords(data),
  lifts: new Set([...(await allMovements(data)).values()].filter((m) => m.isLift).map((m) => m.id)),
}));

/** The offers still open. */
export const readOffers = shared(async (data: Database) => {
  const read = await offersData(data);
  return automaticPrsOffers(read.sessions, read.records, read.lifts);
});

const offerOf = async (data: Database, setId: string) => (await readOffers(data)).find((o) => o.set.id === setId);

export async function addOffer(data: Database, setId: string): Promise<void> {
  const offer = await offerOf(data, setId);
  const record = offer && automaticPrsCreate(offer.session, offer.set, new Date().toISOString(), false, newId);
  if (record) await data.write(save(records, record));
}

export async function addAllOffers(data: Database): Promise<void> {
  const read = await offersData(data);
  const added = prOffersAddAll(read.sessions, read.records, new Date().toISOString(), read.lifts, newId);
  if (added.length > 0) await data.write(...added.map((record) => save(records, record)));
}

/** « Ignorer » a line of « PR trouvés »: the set is not offered any more. */
export async function declineOffer(data: Database, setId: string): Promise<void> {
  const offer = await offerOf(data, setId);
  // The offer holds the lifting of its session alone: the whole of it is what is written.
  const whole = offer && (await data.find(sessions, offer.session.id));
  if (whole) await data.write(save(sessions, automaticPrsDecline(whole, setId)));
}
