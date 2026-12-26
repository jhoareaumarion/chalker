import {
  type Brand,
  type ConnectEnd,
  ConnectionError,
  type Connections,
  type Withdrawal,
} from "../connections/connections";
import { localTime } from "../rules/local-time";
import { readingLimit } from "../rules/reading-limit";
import { type Database, remove } from "../storage/database";
import { brandReadings } from "../storage/tables";
import { type Store, store } from "../store";
import type { AskBrand } from "./brand";
import { brandConnected, brandReading, type Reading, type Received, readBrand } from "./reading";

// When the app reads its brands, and how that went, for the screens (#1128, #1129):
// docs/reference/connections-of-the-app.md. What is read is the affair of reading.ts.

export const BRANDS: readonly Brand[] = ["polar", "withings"];

/** Why a reading did not reach its end, as an athlete needs it. */
export type Cut =
  | "offline"
  /** No good answer from the brand, the relay or the phone: tried again later. */
  | "unavailable"
  /** The athlete has conditions to accept at the brand, which gives nothing meanwhile. */
  | "nothing"
  /** The same, but the brand gives a part. */
  | "partial"
  /** The state of the connection says it: paused, lost, or no longer there. */
  | "state";

/** The first reading of a brand, the one after connecting again, one that came just in time, or any other. */
export type Occasion = "first" | "again" | "inTime" | "usual";

export type Counts = Pick<Received, "nights" | "workouts" | "weighIns">;

export interface Ended extends Counts {
  readonly occasion: Occasion;
  /** The athlete asked for it. */
  readonly asked: boolean;
  /** Null when everything was read. */
  readonly cut: Cut | null;
}

export interface BrandRun {
  /** What has come so far; null when no reading is under way. */
  readonly running: Counts | null;
  /** The last one since the app opened. */
  readonly ended: Ended | null;
  /** Disconnected, or being so: the phone has forgotten it before the logbook has. */
  readonly leaving: boolean;
}

export type BrandRuns = Readonly<Record<Brand, BrandRun>>;

const NEVER: BrandRun = { running: null, ended: null, leaving: false };
const NOTHING: Counts = { nights: 0, workouts: 0, weighIns: 0 };

/** Coming back to the front again and again does not ask a brand again and again, nor the opening what was just connected. */
const PAUSE = 5 * 60 * 1000;

const sum = (a: Counts, b: Counts): Counts => ({
  nights: a.nights + b.nights,
  workouts: a.workouts + b.workouts,
  weighIns: a.weighIns + b.weighIns,
});

export interface Outside {
  readonly database: () => Promise<Database>;
  readonly connections: Pick<Store<Connections | null>, "get">;
  readonly connect: (brand: Brand) => Promise<ConnectEnd>;
  readonly ask: AskBrand;
  readonly disconnect: (brand: Brand) => Promise<Withdrawal>;
  readonly zone: () => string;
}

export function automaticReadings({ database, connections, connect, ask, disconnect, zone }: Outside) {
  const runs = store<BrandRuns>({ polar: NEVER, withings: NEVER });
  const change = (brand: Brand, now: Partial<BrandRun>) =>
    runs.set({ ...runs.get(), [brand]: { ...runs.get()[brand], ...now } });
  /** One thing at a time for all the brands: a reading, or what has to come between two. */
  let last: Promise<unknown> = Promise.resolve();
  const inTurn = <T>(work: () => Promise<T>): Promise<T> => {
    const mine = last.then(work);
    last = mine.catch(() => {});
    return mine;
  };
  const waiting = new Map<Brand, Promise<void>>();
  const tried = new Map<Brand, number>();
  /** Those that the athlete asked to read, until that reading ends. */
  const asked = new Set<Brand>();
  /** The page of this brand is open: what it gives is read by `connect`. */
  let connecting: Brand | null = null;

  async function read(brand: Brand, reconnected: boolean) {
    const state = connections.get()?.[brand] ?? "none";
    if (state === "none") return void asked.delete(brand);
    tried.set(brand, Date.now());
    const data = await database();
    const former = await brandReading(data, brand);
    const before = runs.get()[brand].ended;
    const occasion = reconnected ? "again" : former.readAt === null ? "first" : inTime(brand, former.readAt);
    // What a cut left is told with the rest: « 386 pesées reçues ».
    const goesOn = before?.cut && before.occasion === occasion && occasion === "first" ? before : NOTHING;
    /** What the athlete has not read yet stays, whatever the next reading adds: `seen` ends it. */
    const untold = before?.cut === null && before.occasion !== "usual" && occasion === "usual" ? before : null;
    change(brand, { running: goesOn });
    let answered = false;
    const reading = await readBrand(brand, {
      database: data,
      zone: zone(),
      ask: async (...question) => {
        const answer = await ask(...question);
        if (answer.status >= 200 && answer.status < 300) answered = true;
        return answer;
      },
      onReceived: (received) => change(brand, { running: sum(goesOn, received) }),
    }).catch(() => null); // the phone failed, its storage is full for example
    const cut = reading ? cutOf(reading, answered) : "unavailable";
    let ended: Ended | null = null;
    if (reading?.stopped !== "replaced") {
      ended = { ...sum(goesOn, reading ?? NOTHING), occasion, cut, asked: asked.has(brand) };
      if (untold && !ended.asked) {
        if (cut === null) ended = { ...ended, ...sum(untold, ended), occasion: untold.occasion };
        else if (cut === "offline" || cut === "unavailable") ended = untold;
      }
    }
    change(brand, { running: null, ended });
    asked.delete(brand);
  }

  function inTime(brand: Brand, readAt: string): Occasion {
    const limit = readingLimit(brand, readAt, zone());
    const { day } = localTime(new Date(), zone());
    return limit && day >= limit.warnOn && day < limit.before ? "inTime" : "usual";
  }

  /** A brand that waits for its turn, or is being read, is not read twice. */
  function plan(brand: Brand): Promise<void> {
    return waiting.get(brand) ?? waitFor(brand, () => read(brand, false));
  }

  function waitFor(brand: Brand, work: () => Promise<void>): Promise<void> {
    const mine: Promise<void> = inTurn(work).finally(() => {
      if (waiting.get(brand) === mine) waiting.delete(brand);
    });
    waiting.set(brand, mine);
    return mine;
  }

  /** Connected, not being connected, and not asked a moment ago, unless the network or a pause cut it. */
  const due = (brand: Brand) => {
    if ((connections.get()?.[brand] ?? "none") === "none" || brand === connecting) return false;
    const cut = runs.get()[brand].ended?.cut;
    return cut === "offline" || cut === "state" || Date.now() - (tried.get(brand) ?? 0) >= PAUSE;
  };

  /** The access is on the phone: the account may be another one, so the next reading begins from the start. */
  const connected = (brand: Brand) =>
    waitFor(brand, async () => {
      const data = await database();
      const again = (await brandReading(data, brand)).readAt !== null;
      change(brand, { ended: null, leaving: false });
      await brandConnected(data, brand);
      await read(brand, again);
    });

  return {
    get: runs.get,
    subscribe: runs.subscribe,

    /** « Synchroniser maintenant »: its end is told, a missing network too. */
    now(brand: Brand): Promise<void> {
      asked.add(brand);
      return plan(brand);
    },

    /** Those that are connected, one after the other, but for those that were asked a moment ago. */
    async all(): Promise<void> {
      await Promise.all(BRANDS.filter(due).map(plan));
    },

    /** A screen waits for something of this brand: it is read now, unless it was asked a moment ago. */
    async awaited(brand: Brand): Promise<void> {
      if (due(brand)) await plan(brand);
    },

    connected,

    /** Opens the page of the brand; once connected, the first reading has begun when it ends. */
    async connect(brand: Brand): Promise<ConnectEnd> {
      connecting = brand;
      try {
        const end = await connect(brand);
        if (end.end === "connected") {
          change(brand, { running: NOTHING, leaving: false });
          void connected(brand).catch(() => change(brand, { running: null }));
        }
        return end;
      } finally {
        connecting = null;
      }
    },

    /**
     * Forgets the access, then where the reading was: without that, the brand would be one to connect again. What was
     * received stays. Fails when the phone could not forget it: the brand is still connected.
     */
    async leave(brand: Brand): Promise<Withdrawal> {
      change(brand, { leaving: true });
      try {
        const withdrawal = await disconnect(brand);
        // After the reading under way, which without an access soon ends, and would write its row again.
        await inTurn(async () => (await database()).write(remove(brandReadings, brand)));
        change(brand, { running: null, ended: null });
        return withdrawal;
      } catch (error) {
        change(brand, { leaving: false });
        throw error;
      }
    },

    /** The page of the brand is left: what it said of the last reading was read, unless something is still missing. */
    seen(brand: Brand) {
      const { ended } = runs.get()[brand];
      if (ended && (ended.cut === null || ended.occasion !== "first"))
        change(brand, { ended: { ...ended, asked: false, occasion: "usual" } });
    },

    /** Everything was erased, or another logbook put in place. */
    forget() {
      tried.clear();
      runs.set({ polar: NEVER, withings: NEVER });
    },
  };
}

function cutOf({ stopped, cause }: Reading, answered: boolean): Cut | null {
  switch (stopped) {
    case null:
      return null;
    case "partial":
      return answered ? "partial" : "nothing";
    case "unanswered": {
      const problem = cause instanceof ConnectionError ? cause.problem : "unavailable";
      if (problem === "offline") return "offline";
      return problem === "paused" || problem === "lost" || problem === "not-connected" ? "state" : "unavailable";
    }
    default:
      return "unavailable";
  }
}
