import { type Benchmark, newBenchmarkCatalogue } from "../../src/rules/benchmark-catalogue";
import type { Day } from "../../src/rules/days";
import { Decimal } from "../../src/rules/decimal";
import { type Movement, type Movements, movementKeyOf } from "../../src/rules/movement";
import { newMovementCatalogue, type SeedMovement } from "../../src/rules/movement-catalogue";
import type { PlaceCatalogue, TrainingPlace } from "../../src/rules/place-catalogue";
import type { QuantityUnit } from "../../src/rules/quantity";
import type { RepMaxRecord } from "../../src/rules/rep-max-record";
import type {
  AccessoryPart,
  AmrapPart,
  EmomPart,
  ForTimePart,
  FreeFormPart,
  LineQuantity,
  PartMovement,
  RestPart,
  Session,
  SessionPart,
  StrengthPart,
  StrengthSet,
} from "../../src/rules/session";
import { newSkillCatalogue, type Skill } from "../../src/rules/skill-catalogue";
import { inputs } from "./cases";

// The made-up data of MadeUp.cs, for the tests of the rules, and the same builders. Shared by every port, as MadeUp.cs:
// what only one of them needs stays in its test.

interface Entry {
  movement?: Movement;
  seed?: SeedMovement | null;
  skill?: Skill;
  benchmark?: Benchmark;
  place?: TrainingPlace;
}

const entries = [...(inputs("catalogues") as ReadonlyMap<string, Entry>).values()];
const all = <T>(pick: (entry: Entry) => T | null | undefined) => entries.map(pick).filter((e) => e != null);

/** The catalogues of the site: `MadeUp.Movements`, `Skills`, `Benchmarks` and `Places`. */
export const movementCatalogue = newMovementCatalogue(all((e) => e.seed));

const skills = all((e) => e.skill);

export const skillCatalogue = newSkillCatalogue(
  [...new Set(skills.map((s) => s.skillset))].map((key) => ({ key, skills: skills.filter((s) => s.skillset === key) })),
);

export const benchmarkCatalogue = newBenchmarkCatalogue(all((e) => e.benchmark));

export const placeCatalogue: PlaceCatalogue = { all: all((e) => e.place) };

/** `MadeUp.AllMovements` by id: what a rule takes to find the movement of a line. */
export const movements: Movements = new Map(all((e) => e.movement).map((m) => [m.id, m]));

const byKey = new Map([...movements.values()].map((m) => [m.nameKey, m]));

/** `MadeUp.Movement(name)`, for a name of the seed. */
export function movement(name: string): Movement {
  const found = byKey.get(movementKeyOf(name));
  if (!found) throw new Error(`${name} is not in the seed`);
  return found;
}

const readyMade = inputs("sessions") as ReadonlyMap<string, { session: Session }>;

/** `MadeUp.Sessions()`, by the same names. */
export const sessions: ReadonlyMap<string, Session> = new Map(
  [...readyMade].map(([name, { session }]) => [name, session]),
);

let made = 0;

/** An id for what a rule makes: give it to a rule that asks for `newId`. */
export const newId = () => `made-${++made}`;

/** An instant for what does not matter: `MadeUp.Created`. */
export const CREATED = "2026-01-05T08:00:00.000Z";

export function session(performedOn: Day, parts: readonly SessionPart[], more: Partial<Session> = {}): Session {
  return {
    id: newId(),
    performedOn,
    performedAt: "18:30:00",
    notes: null,
    rpe: null,
    durationSeconds: null,
    durationSource: null,
    createdAt: CREATED,
    updatedAt: CREATED,
    isPlanned: false,
    plannedSkills: [],
    areaKey: null,
    plannedLifts: [],
    remindedBeforeAt: null,
    remindedAfterAt: null,
    plannedSets: [],
    parts: parts.map((part, position) => ({ ...part, position })),
    ...more,
  };
}

const anyPart = () => ({
  id: newId(),
  position: 0,
  description: null,
  sourceKind: "manual" as const,
  times: 1,
  blockRounds: null,
  isWarmup: false,
  sourceText: null,
  benchmarkKey: null,
  benchmarkVersion: null,
  movements: [],
});

export const freeForm = (description: string): FreeFormPart => ({ ...anyPart(), type: "free_form", description });

export const rest = (restSeconds: number): RestPart => ({ ...anyPart(), type: "rest", restSeconds });

/** A Renfo. The lines of each part are those of `line`, in order. */
export const accessory = (lines: readonly Line[], more: Partial<AccessoryPart> = {}): AccessoryPart => ({
  ...anyPart(),
  type: "accessory",
  movements: placed(lines),
  ...more,
});

/** An AMRAP without a score, as in a plan: give it with `more`. */
export const amrap = (durationSeconds: number, lines: readonly Line[], more: Partial<AmrapPart> = {}): AmrapPart => ({
  ...anyPart(),
  type: "amrap",
  durationSeconds,
  rounds: null,
  extraReps: null,
  lastRoundReps: null,
  movements: placed(lines),
  ...more,
});

/** A For Time without a score, as in a plan: give it with `more`. */
export const forTime = (
  timeCapSeconds: number | null,
  lines: readonly Line[],
  more: Partial<ForTimePart> = {},
): ForTimePart => ({
  ...anyPart(),
  type: "for_time",
  timeCapSeconds,
  outcome: null,
  timeSeconds: null,
  repsMissing: null,
  repsAtCap: null,
  movements: placed(lines),
  ...more,
});

/** An EMOM without a score, as in a plan: give it with `more`. */
export const emom = (
  intervalSeconds: number,
  intervalCount: number,
  lines: readonly Line[],
  more: Partial<EmomPart> = {},
): EmomPart => ({
  ...anyPart(),
  type: "emom",
  intervalSeconds,
  intervalCount,
  totalReps: null,
  movements: placed(lines),
  ...more,
});

/** A Force part with the sets of `set`, in order. */
export const strength = (sets: readonly StrengthSet[], more: Partial<StrengthPart> = {}): StrengthPart => ({
  ...anyPart(),
  type: "strength",
  firstPrSearch: false,
  capSeconds: 1200,
  note: null,
  sets: sets.map((s, position) => ({ ...s, position })),
  ...more,
});

/** A set whose load is noted, as every set of the site. */
export type LoadedSet = StrengthSet & { readonly loadKg: Decimal };

/** A set of a lift: `set("Back squat", 5, "82.5")`. */
export const set = (
  lift: string,
  reps: number,
  loadKg: number | string,
  more: Partial<StrengthSet & { loadKg: Decimal }> = {},
): LoadedSet => ({
  id: newId(),
  isWarmup: false,
  position: 0,
  movementId: movement(lift).id,
  reps,
  loadKg: Decimal.of(loadKg),
  prDeclined: false,
  failed: false,
  repsInReserve: null,
  prescribedPercent: null,
  ...more,
});

/** The sets of a line, without their places, which the part gives. */
export type Line = readonly PartMovement[];

/** A line of one set or more, by the reps of each: `line("Run", [null], [quantity("m", 400)])`. */
export const line = (
  name: string,
  reps: readonly (number | null)[],
  quantities: readonly LineQuantity[] = [],
  more: Partial<PartMovement> = {},
): Line =>
  reps.map((count) => ({
    id: newId(),
    position: 0,
    setPosition: 0,
    movementId: movement(name).id,
    isWarmup: false,
    isBuyIn: false,
    intervalSeconds: null,
    block: 0,
    reps: count,
    prDeclined: false,
    restSeconds: null,
    quantities: quantities.map((q) => ({ ...q, id: newId() })),
    ...more,
  }));

/** A rest line, with the seconds of each of its sets. */
export const restLine = (...seconds: readonly number[]): Line =>
  seconds.flatMap((restSeconds) => line("Rest", [null], [], { restSeconds }));

export const quantity = (unit: QuantityUnit, value: number | string, pair = false): LineQuantity => ({
  id: newId(),
  unit,
  value: Decimal.of(value),
  pair,
});

const placed = (lines: readonly Line[]) =>
  lines.flatMap((sets, position) => sets.map((s, setPosition) => ({ ...s, position, setPosition })));

export const record = (
  lift: string,
  reps: number,
  loadKg: number | string,
  performedOn: Day,
  more: Partial<RepMaxRecord> = {},
): RepMaxRecord => ({
  id: newId(),
  movementId: movement(lift).id,
  sessionId: null,
  reps,
  loadKg: Decimal.of(loadKg),
  performedOn,
  note: null,
  notifiedAt: CREATED,
  createdAt: CREATED,
  updatedAt: CREATED,
  ...more,
});
