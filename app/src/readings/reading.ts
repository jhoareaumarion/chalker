import type { Day } from "../rules/days";
import { type ReadBrand, readingLimitMissed } from "../rules/reading-limit";
import { type Change, type Database, type Read, save } from "../storage/database";
import { athletes, type BrandReading, brandReadings } from "../storage/tables";
import { type AskBrand, type BrandAnswer, ReadingStopped, type Stopped } from "./brand";
import { readPolar } from "./polar";
import { readWithings } from "./withings";

// Reads a brand and puts what it gives in the logbook (#1128, #1129): docs/reference/brand-readings.md.

/** What a reading put in the logbook. Counted once written. */
export interface Received {
  readonly nights: number;
  readonly workouts: number;
  readonly weighIns: number;
  /** Those that were there, and that the brand now gives otherwise. */
  readonly corrected: number;
  /** Those that came without what they cannot do without, and are left out. */
  readonly unread: number;
}

export interface Reading extends Received {
  /** Null when everything was read to the end. */
  readonly stopped: Stopped | null;
  /** What `AskBrand` rejected with, when it is `unanswered`. */
  readonly cause: unknown;
}

export interface ReadingContext {
  readonly database: Database;
  readonly ask: AskBrand;
  /** The time zone of the phone. */
  readonly zone: string;
  /** Told each time something was written, for a screen. */
  readonly onReceived?: (received: Received) => void;
}

/** What the reader of a brand is given. */
export interface Reader {
  /** The status and body of a success; ends the reading on anything else, but the `expected` statuses. */
  ask(path: string, fields?: Readonly<Record<string, string>>, ...expected: readonly number[]): Promise<BrandAnswer>;
  /** One transaction, in the logbook that the reading began in. What it received counts once it is written. */
  change(work: (read: Read, counts: Counts) => Promise<readonly Change[]>): Promise<void>;
  readonly cursor: string | null;
  readonly zone: string;
}

export type Counts = { -readonly [Name in keyof Received]: number };

/** Reads to the end what is new, and gives the next cursor. */
const readers: Readonly<Record<ReadBrand, (reader: Reader) => Promise<string | null>>> = {
  polar: readPolar,
  withings: readWithings,
};

const NOTHING: Received = { nights: 0, workouts: 0, weighIns: 0, corrected: 0, unread: 0 };

const underWay = new WeakMap<Database, Map<ReadBrand, Promise<Reading>>>();

/**
 * Reads what is new at a brand. Asked again while it reads, it gives the reading under way. An error of the phone, a full
 * storage, rejects; all else is in `stopped`.
 */
export function readBrand(brand: ReadBrand, context: ReadingContext): Promise<Reading> {
  const all = underWay.get(context.database) ?? new Map<ReadBrand, Promise<Reading>>();
  underWay.set(context.database, all);
  const reading = all.get(brand) ?? read(brand, context).finally(() => all.delete(brand));
  all.set(brand, reading);
  return reading;
}

async function read(brand: ReadBrand, { database, ask, zone, onReceived }: ReadingContext): Promise<Reading> {
  const logbook = database.logbook.get();
  const began = new Date();
  const former = await brandReading(database, brand);
  let received = NOTHING;

  const change = async (work: (read: Read) => Promise<readonly Change[]>) => {
    const isThere = await database.changeIn(logbook, async (read) => {
      // This row tells that there is a logbook: the athlete may have erased everything while a brand answered.
      if ((await read(athletes, "true")).length === 0) throw new ReadingStopped("replaced");
      return work(read);
    });
    if (!isThere) throw new ReadingStopped("replaced");
  };
  const reader: Reader = {
    zone,
    cursor: former.cursor,
    async ask(path, fields = {}, ...expected) {
      const answer = await ask(brand, path, fields).catch((cause: unknown) => {
        throw new ReadingStopped("unanswered", cause);
      });
      const stopped = expected.includes(answer.status) ? null : stoppedBy(answer.status);
      if (stopped !== null) throw new ReadingStopped(stopped);
      return answer;
    },
    async change(work) {
      const counts: Counts = { ...received };
      await change((read) => work(read, counts));
      if (Object.keys(NOTHING).every((name) => counts[name as keyof Received] === received[name as keyof Received]))
        return;
      received = counts;
      onReceived?.(received);
    },
  };

  try {
    const cursor = await readers[brand](reader);
    // From the beginning of the reading: what a brand received since is for the next one.
    const missed = readingLimitMissed(brand, former.readAt, began, zone);
    await change((read) =>
      kept(read, brand, (now) => ({
        ...now,
        cursor,
        readAt: began.toISOString(),
        // Not seen yet by the athlete, the former ones stay with those of now.
        missedFrom: now.missedFrom ?? missed?.from ?? null,
        missedTo: missed?.to ?? now.missedTo,
      })),
    );
    return { ...received, stopped: null, cause: null };
  } catch (error) {
    if (!(error instanceof ReadingStopped)) throw error;
    return { ...received, stopped: error.why, cause: error.cause ?? null };
  }
}

function stoppedBy(status: number): Stopped | null {
  if (status >= 200 && status < 300) return null;
  if (status === 401) return "refused";
  if (status === 403) return "partial";
  return status === 429 ? "tooMany" : "unavailable";
}

const newReading = (brand: ReadBrand): BrandReading => ({
  id: brand,
  cursor: null,
  readAt: null,
  missedFrom: null,
  missedTo: null,
});

const kept = async (read: Read, brand: ReadBrand, change: (now: BrandReading) => BrandReading) => [
  save(brandReadings, change((await read(brandReadings, "id = ?", brand))[0] ?? newReading(brand))),
];

/** Where the reading of a brand is: its last one, and the days it missed. For `readingLimit` and the screens. */
export const brandReading = async (database: Database, brand: ReadBrand): Promise<BrandReading> =>
  (await database.find(brandReadings, brand)) ?? newReading(brand);

/** To call after each sign-in to a brand: the account may be another one, so the next reading begins from the start. */
export async function brandConnected(database: Database, brand: ReadBrand): Promise<void> {
  await database.changeIn(database.logbook.get(), (read) => kept(read, brand, (now) => ({ ...now, cursor: null })));
}

/** The athlete has seen which days are missing, up to this one: it is not said again. */
export async function missedDaysSeen(database: Database, brand: ReadBrand, to: Day): Promise<void> {
  await database.changeIn(database.logbook.get(), (read) =>
    kept(read, brand, (now) => (now.missedTo === to ? { ...now, missedFrom: null, missedTo: null } : now)),
  );
}
