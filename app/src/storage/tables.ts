import type { Athlete } from "../rules/athlete";
import type { BodyWeight } from "../rules/body-weight";
import type { Booking } from "../rules/bookings";
import type { Day } from "../rules/days";
import { Decimal } from "../rules/decimal";
import type { Movement } from "../rules/movement";
import type { Night } from "../rules/night";
import type { PrAttemptDismissal } from "../rules/pr-attempt-dismissal";
import { type QuantityUnit, quantityCode, quantityFromCode } from "../rules/quantity";
import type { RepMaxRecord } from "../rules/rep-max-record";
import type {
  FreeFormPart,
  LineQuantity,
  MaxUnit,
  PartMovement,
  PartType,
  PlanAdjustment,
  PlannedSet,
  Session,
  SessionPart,
  StrengthSet,
} from "../rules/session";
import type { SkillAchievement } from "../rules/skill-achievement";
import type { Workout } from "../rules/workout";
import { type Row, type Statement, statement, type Value } from "./sqlite";

// How each type of the rules is kept: one table each, and six for a session. A column has the name of its property,
// session_id for sessionId. A property that a type gains is a type error here until it has its column.

type Query = (sql: string, values: readonly Value[]) => Promise<readonly Row[]>;

/** A type that the database keeps: what `Database` reads and writes. */
export interface Kind<T> {
  save(value: T): readonly Statement[];
  remove(id: string): readonly Statement[];
  /** `where` is SQL on the columns of the table, in the order of the kind. */
  read(query: Query, where: string, values: readonly Value[]): Promise<readonly T[]>;
}

/** How a value is written in its column, and read again. */
interface Column<T> {
  readonly write: (value: T) => Value;
  readonly read: (value: Value) => T;
}

const plain = <T extends Value>(): Column<T> => ({ write: (value) => value, read: (value) => value as T });

const truth: Column<boolean> = { write: Number, read: (value) => value === 1 };

/** Never as a number, which would not keep it exactly. In SQL, compare it with `cast(load_kg as real)`. */
const decimal: Column<Decimal> = { write: String, read: (value) => Decimal.of(String(value)) };

const unit: Column<QuantityUnit> = {
  write: quantityCode,
  read: (value) => {
    const found = quantityFromCode(String(value));
    if (!found) throw new Error(`${value} is not a unit`);
    return found;
  },
};

const json = <T>(): Column<T> => ({
  write: (value) => JSON.stringify(value),
  read: (value) => JSON.parse(String(value)),
});

const list = <T extends string | number | null>() => json<readonly T[]>();

const orNull = <T>({ write, read }: Column<T>): Column<T | null> => ({
  write: (value) => (value === null ? null : write(value)),
  read: (value) => (value === null ? null : read(value)),
});

type Columns<T> = { readonly [Key in keyof T]-?: Column<T[Key]> };

const snake = (name: string) => name.replace(/[A-Z]/g, (letter) => `_${letter.toLowerCase()}`);

/** The rows of a table. `parent` is the column that holds the id of the row they belong to. */
function rowsOf<T>(table: string, columns: Columns<T>, parent?: string) {
  const all = Object.entries(columns) as [keyof T & string, Column<unknown>][];
  const names = [...all.map(([key]) => snake(key)), ...(parent ? [parent] : [])];
  const insert = `insert into ${table} (${names.join(", ")}) values (${names.map(() => "?").join(", ")})`;
  const update = names.filter((name) => name !== "id").map((name) => `${name} = excluded.${name}`);
  const write = (value: T, parentId?: string) => [
    ...all.map(([key, column]) => {
      // The plugin would keep a null: a property that a document from elsewhere lacks would be lost without a word.
      if (value[key] === undefined) throw new Error(`${table} has no ${key}`);
      return column.write(value[key]);
    }),
    ...(parentId === undefined ? [] : [parentId]),
  ];
  return {
    insert: (value: T, parentId?: string) => statement(insert, ...write(value, parentId)),
    /** In place of the row with the same id, which stays the same row for those that name it. */
    save: (value: T) => statement(`${insert} on conflict (id) do update set ${update.join(", ")}`, ...write(value)),
    async read(query: Query, rest: string, values: readonly Value[]) {
      const rows = await query(`select ${names.join(", ")} from ${table} ${rest}`, values);
      return rows.map((row) => ({
        parentId: parent ? String(row[parent]) : "",
        value: Object.fromEntries(all.map(([key, column]) => [key, column.read(row[snake(key)] ?? null)])) as T,
      }));
    },
  };
}

function kind<T extends { readonly id: string }>(table: string, columns: Columns<T>, order: string): Kind<T> {
  const rows = rowsOf(table, columns);
  return {
    save: (value) => [rows.save(value)],
    remove: (id) => [statement(`delete from ${table} where id = ?`, id)],
    read: async (query, where, values) =>
      (await rows.read(query, `where ${where} order by ${order}`, values)).map(({ value }) => value),
  };
}

/** The one row of `athletes`, the same on every phone; also the `createdByAthleteId` of a movement they add. */
export const ATHLETE_ID = "00000000-0000-8000-8000-000000000001";

const settings = kind<Athlete & { readonly id: string }>(
  "athletes",
  {
    id: plain(),
    skillsetOrder: orNull(list()),
    defaultBoxCm: decimal,
    defaultDumbbellKg: decimal,
    defaultKettlebellKg: decimal,
    countdownSeconds: plain(),
    partRestSeconds: plain(),
    weeklyTarget: plain(),
    barKg: plain(),
    sex: plain(),
    heightCm: plain(),
    showsWeightWithPrs: truth,
    polarSensor: plain(),
    garminSensor: plain(),
  },
  "id",
);

/** The settings of the athlete: none until they choose one. `Database.athlete` gives the defaults then. */
export const athletes: Kind<Athlete> = {
  ...settings,
  save: (athlete) => settings.save({ ...athlete, id: ATHLETE_ID }),
  read: async (query, where, values) =>
    (await settings.read(query, where, values)).map(({ id: _, ...athlete }) => athlete),
};

export const movements = kind<Movement>(
  "movements",
  {
    id: plain(),
    name: plain(),
    nameKey: plain(),
    isLift: truth,
    createdByAthleteId: plain(),
    createdAt: plain(),
    completedAt: plain(),
    completionNotifiedAt: plain(),
    completionSeenAt: plain(),
  },
  "name_key",
);

export const records = kind<RepMaxRecord>(
  "rep_max_records",
  {
    id: plain(),
    movementId: plain(),
    sessionId: plain(),
    reps: plain(),
    loadKg: decimal,
    performedOn: plain(),
    note: plain(),
    notifiedAt: plain(),
    createdAt: plain(),
    updatedAt: plain(),
  },
  "performed_on, created_at",
);

export const dismissals = kind<PrAttemptDismissal>(
  "pr_attempt_dismissals",
  { id: plain(), movementId: plain(), reps: plain(), estimateKg: decimal, createdAt: plain() },
  "created_at",
);

/** What is typed of a session before it is saved, or the progress of its run (src/data/sessionDrafts.ts). `content` is JSON. */
export interface SessionDraft {
  /** "new", the id of the session that is corrected, or "run:" and that of the session being done. */
  readonly id: string;
  readonly content: string;
}

export const sessionDrafts = kind<SessionDraft>("session_drafts", { id: plain(), content: plain() }, "id");

export const achievements = kind<SkillAchievement>(
  "skill_achievements",
  {
    id: plain(),
    skillKey: plain(),
    level: plain(),
    achievedOn: plain(),
    note: plain(),
    createdAt: plain(),
    updatedAt: plain(),
  },
  "achieved_on, created_at",
);

export const bodyWeights = kind<BodyWeight>(
  "body_weights",
  {
    id: plain(),
    weightKg: orNull(decimal),
    source: plain(),
    sourceAt: plain(),
    fatMassKg: orNull(decimal),
    muscleMassKg: orNull(decimal),
    measuredOn: plain(),
    measuredAt: plain(),
    createdAt: plain(),
    updatedAt: plain(),
  },
  "measured_on, measured_at, created_at",
);

/** What a watch sent, kept as it arrived: WearableRecord.cs. A large one takes time to read: ask for few at once. */
export interface WearableRecord {
  readonly id: string;
  /** "polar" or "garmin". */
  readonly provider: string;
  /** "workout" or "night". */
  readonly kind: string;
  /** Its identifier at the provider. */
  readonly sourceId: string;
  readonly startsAt: string;
  /** When it was last read. */
  readonly fetchedAt: string;
  /** The JSON, as text. */
  readonly data: string;
}

export const wearableRecords = kind<WearableRecord>(
  "wearable_records",
  {
    id: plain(),
    provider: plain(),
    kind: plain(),
    sourceId: plain(),
    startsAt: plain(),
    fetchedAt: plain(),
    data: plain(),
  },
  "starts_at",
);

export const workouts = kind<Workout>(
  "workouts",
  {
    id: plain(),
    provider: plain(),
    sourceId: plain(),
    sport: plain(),
    startsAt: plain(),
    endsAt: plain(),
    durationSeconds: plain(),
    averageHeartRate: plain(),
    maximumHeartRate: plain(),
    distanceMeters: plain(),
    zoneSeconds: orNull(list()),
    zoneLowerLimits: orNull(list()),
    zoneUpperLimits: orNull(list()),
    heartRate: orNull(list()),
    heartRateSource: plain(),
    device: plain(),
    sessionId: plain(),
    dismissedSessionId: plain(),
  },
  "starts_at",
);

export const nights = kind<Night>(
  "nights",
  {
    id: plain(),
    provider: plain(),
    wakeDate: plain(),
    sourceIds: list(),
    startsAt: plain(),
    endsAt: plain(),
    durationSeconds: plain(),
    meanRmssd: plain(),
    meanHeartRate: plain(),
  },
  "wake_date, provider",
);

/** What the athlete answered before a session (ADR 0070): each null when not given, never 0. */
export interface Feeling {
  /** 0 to 10. */
  readonly fatigue: number | null;
  /** 0 to 6. */
  readonly soreness: number | null;
  /** When the answers were last given. */
  readonly ratedAt: string;
}

/** `id` is that of the session, which takes its row with it. Health data: never in a log. */
export interface SessionFeeling extends Feeling {
  readonly id: string;
}

export const sessionFeelings = kind<SessionFeeling>(
  "session_feelings",
  { id: plain(), fatigue: plain(), soreness: plain(), ratedAt: plain() },
  "rated_at",
);

/** The figures that a copy of the site shows: src/site-copy/check.ts counts them in the database of the app. */
export interface CopyFigures {
  readonly sessions: number;
  readonly records: number;
  readonly prs: number;
  /** The skills at their goal. */
  readonly skills: number;
  /** Reps × load of the sets of the Force parts, warm-ups and failed sets included; an exact decimal. */
  readonly totalKg: string;
  readonly addedMovements: number;
  /** Nights and workouts. */
  readonly watch: number;
}

/** What a copy of the site can differ by, in the order of the screen. */
export const COPY_AREAS = [
  "sessions",
  "content",
  "records",
  "prs",
  "skills",
  "loads",
  "weights",
  "watch",
  "archive",
  "dismissals",
] as const;

/** One thing that is not the same on the site and here. */
export interface CopyDifference {
  readonly area: (typeof COPY_AREAS)[number];
  /** The two figures: numbers of rows, or exact decimals when they are loads. */
  readonly site: string;
  readonly here: string;
  readonly unit: "kg" | null;
  /** What is on the site and not here, then what is on both but not the same, by name, when the site tells. */
  readonly missing: readonly string[];
  readonly changed: readonly string[];
}

/** The last copy of the history from the site. */
export interface SiteCopy {
  /** By the clock of the phone, as `changed_at` is: what was changed since is later. */
  readonly copiedAt: string;
  readonly figures: CopyFigures;
  /** Those the athlete kept the copy with; none when everything matched. */
  readonly differences: readonly CopyDifference[];
}

const copies = kind<SiteCopy & { readonly id: string }>(
  "site_copies",
  { id: plain(), copiedAt: plain(), figures: json(), differences: json() },
  "id",
);

/** One row at most, none without a copy. */
export const siteCopies: Kind<SiteCopy> = {
  ...copies,
  save: (copy) => copies.save({ ...copy, id: "site" }),
  read: async (query, where, values) => (await copies.read(query, where, values)).map(({ id: _, ...copy }) => copy),
};

/** A row that is on the site and that the athlete was told would not come. */
export interface LeftOut {
  readonly table: string;
  readonly id: string;
  /** When it was last changed on the site: changed again, it is another one to tell. */
  readonly at: string;
}

/** The passage from the site to the app (src/switch/), from the copy that was checked. */
export interface SiteSwitch {
  /** What the server calls that copy, to give back with the switch. */
  readonly copy: string;
  /** By the clock of the server, as `backupReceivedAt`. */
  readonly exportedAt: string;
  /** By that of the phone. */
  readonly copiedAt: string;
  /** Those of the copy. */
  readonly figures: CopyFigures;
  /** The logbook that goes on: that of the site, or the one that was on this phone. */
  readonly kept: "site" | "phone";
  readonly leftOut: readonly LeftOut[];
  /** Begun at the first opening: until the switch there is no other logbook here. */
  readonly first: boolean;
  /** The backup that the switch names. */
  readonly backupId: string | null;
  readonly backupReceivedAt: string | null;
  /** The switch was asked for with that backup: the answer may be lost. */
  readonly askedAt: string | null;
  /** The two dates of the server, once it is done. */
  readonly switchedAt: string | null;
  readonly deletionFrom: Day | null;
}

const switches = kind<SiteSwitch & { readonly id: string }>(
  "site_switches",
  {
    id: plain(),
    copy: plain(),
    exportedAt: plain(),
    copiedAt: plain(),
    figures: json(),
    kept: plain(),
    leftOut: json(),
    first: truth,
    backupId: plain(),
    backupReceivedAt: plain(),
    askedAt: plain(),
    switchedAt: plain(),
    deletionFrom: plain(),
  },
  "id",
);

/** One row at most, none for who never began it. */
export const siteSwitches: Kind<SiteSwitch> = {
  ...switches,
  save: (one) => switches.save({ ...one, id: "site" }),
  read: async (query, where, values) => (await switches.read(query, where, values)).map(({ id: _, ...one }) => one),
};

/** Where the reading of a brand is, and what came too late (src/readings/). */
export interface BrandReading {
  /** "polar" or "withings". */
  readonly id: string;
  /** What the next reading goes on from, in the words of the brand; null to begin from the start. */
  readonly cursor: string | null;
  /** The last time that everything was read to the end; null before the first one. */
  readonly readAt: string | null;
  /** The days that the brand no longer gave, until the athlete has seen it; null together. */
  readonly missedFrom: Day | null;
  readonly missedTo: Day | null;
}

export const brandReadings = kind<BrandReading>(
  "brand_readings",
  { id: plain(), cursor: plain(), readAt: plain(), missedFrom: plain(), missedTo: plain() },
  "id",
);

export const bookings = kind<Booking>(
  "bookings",
  { id: plain(), name: plain(), day: plain(), startsAt: plain(), endsAt: plain(), notGoing: truth },
  "day, starts_at, name, id",
);

// A session and what it is made of.

type SessionRow = Omit<Session, "parts" | "plannedSets" | "adjustment"> & {
  readonly adjustment: PlanAdjustment | null;
};

const sessionRows = rowsOf<SessionRow>("sessions", {
  id: plain(),
  performedOn: plain(),
  performedAt: plain(),
  notes: plain(),
  rpe: plain(),
  durationSeconds: plain(),
  durationSource: plain(),
  createdAt: plain(),
  updatedAt: plain(),
  isPlanned: truth,
  plannedSkills: list(),
  areaKey: plain(),
  plannedLifts: list(),
  remindedBeforeAt: plain(),
  remindedAfterAt: plain(),
  adjustment: plain(),
});

type PlannedSetRow = Omit<PlannedSet, "repsInReserve"> & { readonly repsInReserve: number | null };

const plannedSetRows = rowsOf<PlannedSetRow>(
  "planned_sets",
  {
    id: plain(),
    position: plain(),
    movementId: plain(),
    reps: plain(),
    loadKg: orNull(decimal),
    pair: truth,
    seconds: plain(),
    heldSeconds: plain(),
    isWarmup: truth,
    repsInReserve: plain(),
  },
  "session_id",
);

type PartOf<Type extends PartType> = Extract<SessionPart, { type: Type }>;
type CommonKey = keyof FreeFormPart;
type KeyOf<Part> = Part extends unknown ? keyof Part : never;
type ValueOf<Part, Key> = Part extends unknown ? (Key extends keyof Part ? Part[Key] : never) : never;

/** A row of `session_parts`: the properties of every type of part, null for the other types. */
type PartRow = {
  readonly [Key in Exclude<KeyOf<SessionPart>, "movements" | "sets">]:
    | Exclude<ValueOf<SessionPart, Key>, undefined>
    | (Key extends CommonKey ? never : null);
};

/** The properties of each type of part, beside those of all. */
const own: { readonly [Type in PartType]: Readonly<Record<Exclude<keyof PartOf<Type>, CommonKey>, true>> } = {
  free_form: {},
  accessory: {},
  rest: { restSeconds: true },
  amrap: { durationSeconds: true, rounds: true, extraReps: true, lastRoundReps: true },
  for_time: { timeCapSeconds: true, outcome: true, timeSeconds: true, repsMissing: true, repsAtCap: true },
  emom: { intervalSeconds: true, intervalCount: true, totalReps: true },
  strength: { firstPrSearch: true, capSeconds: true, setRestSeconds: true, note: true, sets: true },
};

const ownColumns: Omit<Columns<PartRow>, CommonKey> = {
  restSeconds: plain(),
  durationSeconds: plain(),
  rounds: plain(),
  extraReps: plain(),
  lastRoundReps: orNull(list()),
  timeCapSeconds: plain(),
  outcome: plain(),
  timeSeconds: plain(),
  repsMissing: plain(),
  repsAtCap: plain(),
  intervalSeconds: plain(),
  intervalCount: plain(),
  totalReps: plain(),
  firstPrSearch: orNull(truth),
  capSeconds: plain(),
  setRestSeconds: plain(),
  note: plain(),
};

const noOwn = Object.fromEntries(Object.keys(ownColumns).map((key) => [key, null])) as Omit<PartRow, CommonKey>;

const partRows = rowsOf<PartRow>(
  "session_parts",
  {
    id: plain(),
    type: plain(),
    position: plain(),
    description: plain(),
    sourceKind: plain(),
    times: plain(),
    blockRounds: orNull(list()),
    isWarmup: truth,
    sourceText: plain(),
    benchmarkKey: plain(),
    benchmarkVersion: plain(),
    ...ownColumns,
  },
  "session_id",
);

const strengthSetRows = rowsOf<StrengthSet>(
  "strength_sets",
  {
    id: plain(),
    isWarmup: truth,
    position: plain(),
    movementId: plain(),
    reps: plain(),
    loadKg: orNull(decimal),
    prDeclined: truth,
    failed: truth,
    repsInReserve: plain(),
    prescribedPercent: plain(),
  },
  "part_id",
);

type LineRow = Omit<PartMovement, "quantities" | "maxUnit"> & { readonly maxUnit: MaxUnit | null };

const lineRows = rowsOf<LineRow>(
  "part_movements",
  {
    id: plain(),
    position: plain(),
    setPosition: plain(),
    movementId: plain(),
    isWarmup: truth,
    isBuyIn: truth,
    intervalSeconds: plain(),
    block: plain(),
    reps: plain(),
    prDeclined: truth,
    restSeconds: plain(),
    maxUnit: plain(),
  },
  "part_id",
);

const quantityRows = rowsOf<LineQuantity>(
  "part_movement_quantities",
  { id: plain(), unit, value: decimal, pair: truth },
  "part_movement_id",
);

function insertPart(part: SessionPart, sessionId: string): readonly Statement[] {
  return [
    partRows.insert({ ...noOwn, ...part }, sessionId),
    ...(part.type === "strength" ? part.sets.map((set) => strengthSetRows.insert(set, part.id)) : []),
    ...part.movements.flatMap((set) => [
      lineRows.insert({ ...set, maxUnit: set.maxUnit ?? null }, part.id),
      ...set.quantities.map((quantity) => quantityRows.insert(quantity, set.id)),
    ]),
  ];
}

/** Rows by the id of what they belong to, in the order they were written. */
function byParent<T>(rows: readonly { readonly parentId: string; readonly value: T }[]) {
  const groups = new Map<string, T[]>();
  for (const { parentId, value } of rows) {
    const group = groups.get(parentId);
    if (group) group.push(value);
    else groups.set(parentId, [value]);
  }
  return (id: string): readonly T[] => groups.get(id) ?? [];
}

/** A session with its parts, their sets and lines, and its planned sets: always read and written whole. */
export const sessions: Kind<Session> = {
  /** Its parts are replaced; the records and the workout linked to it stay. */
  save: (session) => [
    sessionRows.save({ ...session, adjustment: session.adjustment ?? null }),
    statement("delete from session_parts where session_id = ?", session.id),
    statement("delete from planned_sets where session_id = ?", session.id),
    ...session.parts.flatMap((part) => insertPart(part, session.id)),
    ...session.plannedSets.map((set) =>
      plannedSetRows.insert({ ...set, repsInReserve: set.repsInReserve ?? null }, session.id),
    ),
  ],
  /** Its records go with it. Its workout stays, without its link. */
  remove: (id) => [statement("delete from sessions where id = ?", id)],
  async read(query, where, values) {
    const those = `(select id from sessions where ${where})`;
    const theirParts = `(select id from session_parts where session_id in ${those})`;
    const theirLines = `(select id from part_movements where part_id in ${theirParts})`;
    const order = "order by performed_on desc, performed_at desc, created_at desc";
    const found = await sessionRows.read(query, `where ${where} ${order}`, values);
    const parts = byParent(await partRows.read(query, `where session_id in ${those} order by rowid`, values));
    const planned = byParent(await plannedSetRows.read(query, `where session_id in ${those} order by rowid`, values));
    const sets = byParent(await strengthSetRows.read(query, `where part_id in ${theirParts} order by rowid`, values));
    const lines = byParent(await lineRows.read(query, `where part_id in ${theirParts} order by rowid`, values));
    const quantities = byParent(
      await quantityRows.read(query, `where part_movement_id in ${theirLines} order by rowid`, values),
    );
    const part = (row: PartRow): SessionPart => {
      // A Force part timed by its duration has no rest at all.
      const foreign = Object.keys(ownColumns).filter(
        (key) => !Object.hasOwn(own[row.type], key) || (key === "setRestSeconds" && row.setRestSeconds === null),
      );
      return {
        ...Object.fromEntries(Object.entries(row).filter(([key]) => !foreign.includes(key))),
        ...(row.type === "strength" && { sets: sets(row.id) }),
        movements: lines(row.id).map(({ maxUnit, ...line }) => ({
          ...line,
          ...(maxUnit && { maxUnit }),
          quantities: quantities(line.id),
        })),
      } as unknown as SessionPart;
    };
    return found.map(({ value: { adjustment, ...value } }) => ({
      ...value,
      ...(adjustment && { adjustment }),
      plannedSets: planned(value.id).map(({ repsInReserve, ...set }) => ({
        ...set,
        ...(repsInReserve !== null && { repsInReserve }),
      })),
      parts: parts(value.id).map(part),
    }));
  },
};
