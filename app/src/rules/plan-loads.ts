import type { Day } from "./days";
import { Decimal } from "./decimal";
import { frenchNumber } from "./french";
import { loadProgressionNext, loadProgressionOf, type Progression } from "./load-progression";
import { type LoadKind, loadStepsMaxReps } from "./load-steps";
import { type Movement, type Movements, movementKeyOf } from "./movement";
import { type MovementCatalogue, movementCatalogueFind, type SeedMovement } from "./movement-catalogue";
import { movementCatalogueRatiosFor } from "./movement-catalogue-rules";
import { type OneRepMax, oneRepMaxesOf } from "./one-rep-maxes";
import type { PlanText } from "./plan-text";
import { quantityCode } from "./quantity";
import {
  PRESCRIPTION_BASE,
  PRESCRIPTION_POWER,
  type Prescription,
  prescriptionEquals,
  RENFO_PLANNER_HOLD_SECONDS,
  renfoPlannerIsHeldInEachHand,
  renfoPlannerIsLoadedHold,
} from "./renfo-planner";
import {
  type LiftMaxes,
  RENFO_PLANNER_BARBELL_REFERENCES,
  RENFO_PLANNER_BELL_REFERENCES,
  RENFO_PLANNER_HOLD_ESTIMATES,
  renfoPlannerBarbellLoad,
  renfoPlannerBellLoad,
  renfoPlannerIsHeld,
  renfoPlannerLoad,
} from "./renfo-planner-rules";
import type { RepMaxRecord } from "./rep-max-record";
import type { Session } from "./session";
import { type StandardKind, standardsFor } from "./standards";
import { compareText } from "./strings";

// Pages/Sessions/Plan.cshtml.cs: the load each movement of a proposed Renfo starts with.

/** What the loads come from, read once for a proposal. */
export interface PlanData {
  readonly catalogue: MovementCatalogue;
  readonly movements: Movements;
  readonly records: readonly RepMaxRecord[];
  /** `planHistory` of the athlete's sessions. */
  readonly history: readonly Session[];
  readonly today: Day;
  /** The ids of the sessions done on a heavy day (heavy-day.ts). */
  readonly heavyDays?: ReadonlySet<string>;
  /** Proposes as the frozen site does, without what ADR 0073 to 0076 changed: for the comparison with the C# only. */
  readonly asSite?: boolean;
}

/** The quantity of a line as the form takes it: the code of its unit, and its value with a comma. */
export interface PlannedLoad {
  readonly unit: string;
  readonly value: string;
  readonly pair: boolean;
}

/** How many sessions the loads lifted are looked for in. */
export const PLAN_HISTORY_SESSIONS = 30;

/** The last plans done, the most recent first: what the athlete really lifted. */
export const planHistory = (sessions: readonly Session[]): readonly Session[] =>
  sessions
    .filter((s) => !s.isPlanned && s.plannedSets.length > 0)
    .toSorted(
      (a, b) =>
        compareText(b.performedOn, a.performedOn) ||
        compareText(b.performedAt, a.performedAt) ||
        Date.parse(b.createdAt) - Date.parse(a.createdAt),
    )
    .slice(0, PLAN_HISTORY_SESSIONS);

/** The athlete's 1RM of the day, recorded or estimated, by the name key of the lift. */
export const planMaxes = (data: Omit<PlanData, "history">): LiftMaxes =>
  Object.fromEntries(
    liftsOf(data).flatMap((lift) => {
      const max = maxOf(data, lift);
      return max ? [[lift.nameKey, max.loadKg]] : [];
    }),
  );

const kilograms = (load: Decimal, pair = false): PlannedLoad => ({
  unit: quantityCode("kg"),
  value: frenchNumber(load, "0.##"),
  pair,
});

/** The load of a movement for its prescription, and in the app what its reps follow. */
export interface PlannedNext {
  /** Null when the athlete chooses it, or for a movement without one. */
  readonly load: PlannedLoad | null;
  /** Null the first time, and for what does not go up in reps: a hold, a power movement. */
  readonly progression: Progression | null;
  /** The days left before the load of a hold may go up; null when it does not wait (ADR 0076). */
  readonly waitDays: number | null;
}

/**
 * What a movement is proposed with, in the app: the reps and the load that follow the last time (ADR 0075), else the load
 * from the 1RM.
 */
export function planNext(data: PlanData, movement: Movement, prescription: Prescription): PlannedNext {
  const seed = movementCatalogueFind(data.catalogue, movement.nameKey);
  const isCounted = !(seed && renfoPlannerIsHeld(seed)) && !prescriptionEquals(prescription, PRESCRIPTION_POWER);
  if (data.asSite || !isCounted) {
    const waitDays = liftedNext(data, movement, prescription)?.waitDays ?? null;
    return { load: planLoadAsSite(data, movement, prescription), progression: null, waitDays };
  }
  const { history, movements, heavyDays, today } = data;
  const kind = loadKindOf(data, movement);
  const after = (loaded: boolean) =>
    loadProgressionOf(history, movements, movement.id, kind, prescription, loaded, today, heavyDays);
  const lifted = after(true);
  if (lifted?.load)
    return { load: kilograms(lifted.load.loadKg, lifted.load.pair), progression: lifted, waitDays: null };
  const load = loadFromMax(data, movement, prescription);
  return { load, progression: load ? null : after(false), waitDays: null };
}

/** The load of a movement for its prescription: `planNext`. */
export const planLoad = (data: PlanData, movement: Movement, prescription: Prescription): PlannedLoad | null =>
  planNext(data, movement, prescription).load;

/**
 * The load of a movement for its prescription. It follows what was lifted from a plan of the same prescription, else it
 * comes from the 1RM. A power movement is at its share of the 1RM, and at what was lifted only without one. Null when
 * the athlete chooses it.
 */
function planLoadAsSite(data: PlanData, movement: Movement, prescription: Prescription): PlannedLoad | null {
  const lifted = () => liftedLoad(data, movement, prescription);
  const fromMax = () => loadFromMax(data, movement, prescription);
  return prescriptionEquals(prescription, PRESCRIPTION_POWER) ? (fromMax() ?? lifted()) : (lifted() ?? fromMax());
}

/**
 * The one quantity of a held movement: the load of one that has a load, empty when there is nothing to work it out from,
 * its time then being told beside it; else the time.
 */
export function planHold(data: PlanData, movement: Movement): PlannedLoad {
  const load = planLoad(data, movement, PRESCRIPTION_BASE);
  if (load) return load;
  return renfoPlannerIsLoadedHold(movement.name)
    ? { unit: quantityCode("kg"), value: "", pair: renfoPlannerIsHeldInEachHand(movement.name) }
    : { unit: quantityCode("second"), value: String(RENFO_PLANNER_HOLD_SECONDS), pair: false };
}

/**
 * The barbell load a movement would have, for the area to cap (`AreaFilter.barbellKg`); null for a movement without a
 * barbell or without a load. The site reads the comma of the form as one between thousands, so that 52,5 kg counts there as
 * 525: the app does not repeat that fault (#1117).
 */
export function planBarbellKg(data: PlanData, seed: SeedMovement, prescription: Prescription): Decimal | null {
  if (!seed.isLift && !seed.implements?.includes("barbell")) return null;
  const key = movementKeyOf(seed.name);
  const movement = [...data.movements.values()].find((m) => m.nameKey === key);
  if (!movement) return null;
  const proposed = renfoPlannerIsHeld(seed) ? planHold(data, movement) : planLoad(data, movement, prescription);
  const digits = proposed?.unit === quantityCode("kg") ? proposed.value.replace(",", ".") : "";
  return digits === "" ? null : Decimal.of(digits);
}

/** The load proposed for a loaded hold; `value` is empty when there is nothing to work it out from. */
export interface HoldLoad {
  readonly value: string;
  /** It comes from a 1RM estimated from another lift. */
  readonly estimated: boolean;
  /** Where it comes from, in words. */
  readonly hint: string;
}

/** The load proposed for a loaded hold, with where it comes from; null for any other movement. */
export function planHoldOf(data: PlanData, movement: Movement, barKg: Decimal, text: PlanText): HoldLoad | null {
  const { name } = movement;
  if (!renfoPlannerIsLoadedHold(name)) return null;

  const lifted = liftedLoad(data, movement, PRESCRIPTION_BASE);
  if (lifted) return { value: lifted.value, estimated: false, hint: text("Plan.Hold.Lifted") };

  const eachHand = renfoPlannerIsHeldInEachHand(name);
  const seconds = String(RENFO_PLANNER_HOLD_SECONDS);
  const load = loadFromMax(data, movement, PRESCRIPTION_BASE);
  if (!load) {
    const hint = eachHand
      ? text("Plan.Hold.None", seconds)
      : text("Plan.Hold.None.Bar", seconds, frenchNumber(barKg, "0.##"));
    return { value: "", estimated: false, hint };
  }

  const { value } = load;
  const reference =
    (own(RENFO_PLANNER_BELL_REFERENCES, name) ?? own(RENFO_PLANNER_BARBELL_REFERENCES, name))?.lift ?? "";
  const max = maxOfLift(data, reference);
  if (!max) {
    const from = own(RENFO_PLANNER_HOLD_ESTIMATES, name)?.from ?? "";
    const known = maxOfLift(data, from);
    return { value, estimated: true, hint: text("Plan.Hold.Estimated", from, known ? half(known) : "", reference) };
  }

  const recorded = max.source === "recorded" && !max.converted;
  const kind = text(recorded ? "Plan.Hold.Max" : "Plan.Hold.Max.Estimated");
  const share = String(PRESCRIPTION_BASE.loadShare.times(100).toInteger());
  const hint = eachHand
    ? text("Plan.Hold.EachHand", kind, reference, half(max))
    : text("Plan.Hold.Share", share, kind, reference, half(max));
  return { value, estimated: false, hint };
}

/** A 1RM as the pages say it, to 0.5 kg. */
const half = ({ loadKg }: OneRepMax) => frenchNumber(loadKg.times(2).round(0, "awayFromZero").dividedBy(2), "0.##");

/** What the steps of load of a movement depend on. */
export function loadKindOf({ catalogue }: Pick<PlanData, "catalogue">, movement: Movement): LoadKind {
  const names = movementCatalogueFind(catalogue, movement.nameKey)?.implements ?? null;
  return { bell: standardsFor(names, "kg"), barbell: movement.isLift || names?.includes("barbell") === true };
}

/**
 * The top of the target of a movement at the load proposed: it is higher when the next load is far (ADR 0075). A dumbbell
 * or a kettlebell without a load of its own is proposed with that of the profile.
 */
export function planMaxReps(
  data: PlanData,
  movement: Movement,
  prescription: Prescription,
  load: PlannedLoad | null,
  defaultFor: (kind: StandardKind) => Decimal,
): number {
  const kind = loadKindOf(data, movement);
  const kg = load ? Decimal.of(load.value.replace(",", ".")) : kind.bell && defaultFor(kind.bell);
  return kg ? loadStepsMaxReps(prescription, kg, kind, data.asSite) : prescription.maxReps;
}

/** What follows what was lifted from a plan before; the site lets no time pass between two rises of load. */
function liftedNext(data: PlanData, movement: Movement, prescription: Prescription) {
  const { bell, barbell } = loadKindOf(data, movement);
  const { history, movements, asSite, heavyDays } = data;
  const today = asSite ? null : data.today;
  return loadProgressionNext(history, movements, movement.id, bell, barbell, prescription, asSite, heavyDays, today);
}

/** The load that follows what was lifted from a plan before. */
function liftedLoad(data: PlanData, movement: Movement, prescription: Prescription): PlannedLoad | null {
  const next = liftedNext(data, movement, prescription);
  return next && kilograms(next.loadKg, next.pair);
}

/** The load of a movement from a 1RM, its own or that of its reference lift. */
function loadFromMax(data: PlanData, movement: Movement, prescription: Prescription): PlannedLoad | null {
  const { name } = movement;
  const itself = movement.isLift ? maxOf(data, movement) : null;
  if (itself) return kilograms(renfoPlannerLoad(itself.loadKg, prescription, data.asSite));

  const barbell = own(RENFO_PLANNER_BARBELL_REFERENCES, name);
  if (barbell) {
    const max = maxOfLift(data, barbell.lift);
    if (max) return kilograms(renfoPlannerBarbellLoad(max.loadKg, barbell.share, prescription, data.asSite));
    // Without one, a hold may estimate the 1RM of its reference lift from another lift.
    const estimate = own(RENFO_PLANNER_HOLD_ESTIMATES, name);
    const from = estimate && maxOfLift(data, estimate.from);
    return (
      from &&
      kilograms(renfoPlannerBarbellLoad(from.loadKg.times(estimate.ratio), barbell.share, prescription, data.asSite))
    );
  }

  const reference = own(RENFO_PLANNER_BELL_REFERENCES, name);
  const max = reference && maxOfLift(data, reference.lift);
  const kind = standardsFor(movementCatalogueFind(data.catalogue, movement.nameKey)?.implements ?? null, "kg");
  const load = max && kind && renfoPlannerBellLoad(max.loadKg, reference, kind, prescription);
  return load && kilograms(load, reference.pair);
}

const liftsOf = ({ movements }: Pick<PlanData, "movements">) => [...movements.values()].filter((m) => m.isLift);

const maxOf = (data: Omit<PlanData, "history">, lift: Movement): OneRepMax | null =>
  oneRepMaxesOf(lift.id, data.records, movementCatalogueRatiosFor(data.catalogue, lift, liftsOf(data)), data.today);

/** The 1RM of a lift of the seed, by its name. */
function maxOfLift(data: PlanData, name: string): OneRepMax | null {
  const key = movementKeyOf(name);
  const lift = liftsOf(data).find((m) => m.nameKey === key);
  if (!lift) throw new RangeError(`"${name}" is not a lift`);
  return maxOf(data, lift);
}

const own = <T>(dictionary: Readonly<Record<string, T>>, key: string): T | null =>
  Object.hasOwn(dictionary, key) ? (dictionary[key] ?? null) : null;
