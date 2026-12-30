import { Decimal } from "./decimal";
import { type Movements, movementIsSeeded } from "./movement";
import { type MovementCatalogue, movementCatalogueFind } from "./movement-catalogue";
import type { AmrapPart, EmomPart, ForTimePart, PartMovement, Session, SessionPart } from "./session";
import { type StandardKind, standardsFor, standardsValues } from "./standards";

// SessionAdjustment.cs: the suggestion of the nights applied to a plan before its run. Nothing is saved: the run follows
// the plan as adjusted.

export type AdjustedWhat = "load" | "reps" | "rounds" | "duration" | "intervals";

/** A value that an adjustment changed: a load in kg, a duration in seconds, else a count. */
export interface AdjustedValue {
  /** The part as adjusted: one of the session returned. */
  readonly part: SessionPart;
  /** For a load or reps. */
  readonly movementId: string | null;
  readonly what: AdjustedWhat;
  readonly from: Decimal;
  readonly to: Decimal;
}

export interface LightenedSession {
  readonly session: Session;
  /** What changed, once each, in the order of the plan. */
  readonly changes: readonly AdjustedValue[];
}

/** By how much a plan is lightened. */
export const SESSION_ADJUSTMENT_SHARE = Decimal.of("0.25");

/** The easy minutes of an active recovery. */
export const SESSION_ADJUSTMENT_RECOVERY_MINUTES = 20;

export const SESSION_ADJUSTMENT_LOAD_STEP_KG = Decimal.of("2.5");

export const SESSION_ADJUSTMENT_DURATION_STEP_SECONDS = 60;

const KEPT = Decimal.of(1).minus(SESSION_ADJUSTMENT_SHARE);

/**
 * Lightens a plan: the loads of its Force and Renfo parts and the volume of its WODs, or only the WODs. A warm-up part
 * and the loads of a WOD are kept. `standardOf` gives the standard bells of a line, null for a load in plates.
 */
export function sessionAdjustmentLighten(
  session: Session,
  wodOnly: boolean,
  standardOf: (line: PartMovement) => StandardKind | null,
): LightenedSession {
  const adjusted = new Map<SessionPart, SessionPart>();
  const changes: AdjustedValue[] = [];
  for (const part of session.parts.filter((p) => !p.isWarmup).toSorted((a, b) => a.position - b.position)) {
    const found: Change[] = [];
    const lightened = lighten(part, wodOnly, standardOf, (change) => {
      if (!change.from.equals(change.to) && !found.some((c) => sameChange(c, change))) found.push(change);
    });
    adjusted.set(part, lightened);
    changes.push(...found.map((change) => ({ part: lightened, ...change })));
  }
  return { session: { ...session, parts: session.parts.map((p) => adjusted.get(p) ?? p) }, changes };
}

/** Replaces the parts of a plan by an active recovery, a Free-form part with this description. */
export const sessionAdjustmentRecover = (session: Session, description: string, newId: () => string): Session => ({
  ...session,
  parts: [
    {
      type: "free_form",
      id: newId(),
      position: 0,
      description,
      sourceKind: "manual",
      times: 1,
      blockRounds: null,
      isWarmup: false,
      sourceText: null,
      benchmarkKey: null,
      benchmarkVersion: null,
      movements: [],
    },
  ],
});

/** A load in plates: down to a multiple of 2.5 kg, never under it. */
export function sessionAdjustmentPlates(load: Decimal): Decimal {
  const step = SESSION_ADJUSTMENT_LOAD_STEP_KG;
  if (!load.greaterThan(step)) return load;
  const lighter = load.times(KEPT).dividedBy(step).floor().times(step);
  return lighter.greaterThan(step) ? lighter : step;
}

/** A bell: the heaviest standard under this load, or the load itself when there is none. */
export function sessionAdjustmentStandard(load: Decimal, standards: readonly Decimal[]): Decimal {
  const [heaviest] = standards.filter((s) => s.lessThan(load)).toSorted((a, b) => b.compare(a));
  return heaviest ?? load;
}

/** Reps, rounds or intervals: down to the whole number, never under 1. */
export const sessionAdjustmentFewer = (count: number) =>
  count <= 1 ? count : Math.max(1, Decimal.of(count).times(KEPT).floor().toInteger());

/** The seconds of a WOD: down to the whole minute, never under one. */
export function sessionAdjustmentMinutes(seconds: number): number {
  const step = SESSION_ADJUSTMENT_DURATION_STEP_SECONDS;
  if (seconds <= step) return seconds;
  return Math.max(step, Decimal.of(seconds).times(KEPT).dividedBy(step).floor().toInteger() * step);
}

/** `StandardOf` of the page Run: what `sessionAdjustmentLighten` takes. A movement an athlete added has no standard. */
export function runStandardOf(
  line: PartMovement,
  movements: Movements,
  catalogue: MovementCatalogue,
): StandardKind | null {
  const movement = movements.get(line.movementId);
  if (!movement || !movementIsSeeded(movement)) return null;
  return standardsFor(movementCatalogueFind(catalogue, movement.nameKey)?.implements ?? null, "kg");
}

type Change = Omit<AdjustedValue, "part">;

type Note = (change: Change) => void;

const sameChange = (a: Change, b: Change) =>
  a.movementId === b.movementId && a.what === b.what && a.from.equals(b.from) && a.to.equals(b.to);

function lighten(
  part: SessionPart,
  wodOnly: boolean,
  standardOf: (line: PartMovement) => StandardKind | null,
  note: Note,
): SessionPart {
  switch (part.type) {
    case "strength":
      if (wodOnly) return part;
      return {
        ...part,
        sets: inOrder(part.sets, bySet, (set) => {
          if (set.loadKg === null) return set;
          const loadKg = sessionAdjustmentPlates(set.loadKg);
          note({ movementId: set.movementId, what: "load", from: set.loadKg, to: loadKg });
          return { ...set, loadKg };
        }),
      };
    case "accessory":
      if (wodOnly) return part;
      return {
        ...part,
        movements: inOrder(part.movements, byLine, (line) => ({
          ...line,
          quantities: line.quantities.map((quantity) => {
            if (quantity.unit !== "kg") return quantity;
            const kind = standardOf(line);
            const value = kind
              ? sessionAdjustmentStandard(quantity.value, standardsValues(kind))
              : sessionAdjustmentPlates(quantity.value);
            note({ movementId: line.movementId, what: "load", from: quantity.value, to: value });
            return { ...quantity, value };
          }),
        })),
      };
    case "amrap":
    case "emom":
    case "for_time": {
      let changed = false;
      const lightened = lightenWod(part, (change) => {
        changed ||= !change.from.equals(change.to);
        note(change);
      });
      // It is no longer the benchmark it was an attempt of.
      return changed ? { ...lightened, benchmarkKey: null, benchmarkVersion: null } : part;
    }
    case "free_form":
    case "rest":
      return part;
  }
}

function lightenWod(part: AmrapPart | EmomPart | ForTimePart, note: Note): SessionPart {
  const noted = (what: AdjustedWhat, from: number, to: number, movementId: string | null = null) => {
    note({ movementId, what, from: Decimal.of(from), to: Decimal.of(to) });
    return to;
  };
  const shorter = (seconds: number) => noted("duration", seconds, sessionAdjustmentMinutes(seconds));
  if (part.type === "amrap") return { ...part, durationSeconds: shorter(part.durationSeconds) };
  if (part.type === "emom") {
    const { intervalCount } = part;
    return { ...part, intervalCount: noted("intervals", intervalCount, sessionAdjustmentFewer(intervalCount)) };
  }

  // The rounds of each block, or of the part; one round done once has fewer reps on each line. Then the cap.
  const fewerRounds = (rounds: number) => noted("rounds", rounds, sessionAdjustmentFewer(rounds));
  const lightened: ForTimePart = part.blockRounds
    ? { ...part, blockRounds: part.blockRounds.map(fewerRounds) }
    : part.times > 1
      ? { ...part, times: fewerRounds(part.times) }
      : {
          ...part,
          movements: inOrder(part.movements, byLine, (line) =>
            line.reps === null
              ? line
              : { ...line, reps: noted("reps", line.reps, sessionAdjustmentFewer(line.reps), line.movementId) },
          ),
        };
  const cap = part.timeCapSeconds;
  return { ...lightened, timeCapSeconds: cap === null ? null : shorter(cap) };
}

const bySet = (a: { readonly position: number }, b: { readonly position: number }) => a.position - b.position;

const byLine = (a: PartMovement, b: PartMovement) => a.position - b.position || a.setPosition - b.setPosition;

/** Changes the items one after the other in this order, and gives them back in the order they came in. */
function inOrder<T>(items: readonly T[], compare: (a: T, b: T) => number, change: (item: T) => T): readonly T[] {
  const changed = new Map(items.toSorted(compare).map((item) => [item, change(item)]));
  return items.map((item) => changed.get(item) ?? item);
}
