import type { Decimal } from "./decimal";
import { loadProgressionLast, loadProgressionLastHold } from "./load-progression";
import { type Movements, movementKeyOf } from "./movement";
import { type MovementCatalogue, movementCatalogueFind } from "./movement-catalogue";
import { loadKindOf } from "./plan-loads";
import type { PlanText } from "./plan-text";
import { RENFO_PLANNER_HOLD_SECONDS, RENFO_PLANNER_MAX_HOLD_SECONDS } from "./renfo-planner";
import { renfoTargetOf } from "./renfo-target";
import type { PartMovement, Session } from "./session";

// A day of great fatigue holds the rise of a proposed Renfo (ADR 0075, section 6).

/** From these answers on, of 0 to 10 and of 0 to 6, the day is a heavy one. */
export const HEAVY_FATIGUE = 7;
export const HEAVY_SORENESS = 4;

/** What was answered before a session; null when it was not. */
export interface Felt {
  readonly fatigue: number | null;
  readonly soreness: number | null;
}

/** The answers that make a day heavy, each null when it does not. */
export const heavyAnswers = (felt: Felt | null): Felt => ({
  fatigue: felt?.fatigue != null && felt.fatigue >= HEAVY_FATIGUE ? felt.fatigue : null,
  soreness: felt?.soreness != null && felt.soreness >= HEAVY_SORENESS ? felt.soreness : null,
});

export function isHeavyDay(felt: Felt | null): boolean {
  const { fatigue, soreness } = heavyAnswers(felt);
  return fatigue !== null || soreness !== null;
}

interface Change<T> {
  readonly from: T;
  readonly to: T;
}

/** A line planned above the last time, with what that time had. */
export interface Rise {
  /** The id of the line. */
  readonly line: string;
  readonly movementId: string;
  /** Null when they stay. */
  readonly reps: Change<number> | null;
  readonly load: Change<Decimal> | null;
}

export interface RiseData {
  readonly catalogue: MovementCatalogue;
  readonly movements: Movements;
  /** `planHistory` of the athlete's sessions. */
  readonly history: readonly Session[];
  /** The ids of those done on a heavy day. */
  readonly heavyDays: ReadonlySet<string>;
  readonly text: PlanText;
}

const kilogramsOf = (line: PartMovement) =>
  line.quantities.find(({ unit, value }) => unit === "kg" && value.greaterThan(0))?.value ?? null;

/**
 * The lines of a plan that ask for more than the last time. Only those of a proposed Renfo, told by the target its part
 * says: a power movement follows its 1RM, and what the athlete typed is what they want.
 */
export function risesOf(session: Session, data: RiseData): readonly Rise[] {
  const { catalogue, movements, history, heavyDays, text } = data;
  const [least, most] = [RENFO_PLANNER_HOLD_SECONDS, RENFO_PLANNER_MAX_HOLD_SECONDS].map(String) as [string, string];
  const holds = text("Plan.Part.Hold", least, most);

  const riseOf = (line: PartMovement, description: string): Rise | null => {
    const movement = movements.get(line.movementId);
    if (!movement || movementCatalogueFind(catalogue, movementKeyOf(movement.name))?.power) return null;
    const { id: movementId } = movement;
    const { reps } = line;
    const kg = kilogramsOf(line);
    if (reps === null) {
      const last =
        kg && description.includes(holds) ? loadProgressionLastHold(history, movements, movementId, heavyDays) : null;
      if (!kg || !last || !kg.greaterThan(last.loadKg)) return null;
      return { line: line.id, movementId, reps: null, load: { from: kg, to: last.loadKg } };
    }
    if (!renfoTargetOf(description, movement.name, reps, text)) return null;
    const kind = loadKindOf(data, movement);
    const last = loadProgressionLast(history, movements, movementId, kind, reps, kg !== null, heavyDays);
    if (!last) return null;
    const lastKg = last.load?.loadKg ?? null;
    const isHeavier = kg !== null && lastKg !== null && kg.greaterThan(lastKg);
    const isSame = kg === null || (lastKg !== null && kg.equals(lastKg));
    if (!isHeavier && !(isSame && reps > last.reps)) return null;
    return {
      line: line.id,
      movementId,
      reps: reps === last.reps ? null : { from: reps, to: last.reps },
      load: isHeavier ? { from: kg, to: lastKg } : null,
    };
  };

  return session.parts
    .toSorted((a, b) => a.position - b.position)
    .flatMap((part) => {
      const { description } = part;
      if (part.type !== "accessory" || part.isWarmup || description === null) return [];
      return part.movements
        .filter((line) => !line.isWarmup)
        .toSorted((a, b) => a.position - b.position || a.setPosition - b.setPosition)
        .flatMap((line) => riseOf(line, description) ?? []);
    });
}

/** The plan with these lines back at the reps and the load of the last time. */
export function risesHeld(session: Session, rises: readonly Rise[]): Session {
  if (rises.length === 0) return session;
  const byLine = new Map(rises.map((rise) => [rise.line, rise]));
  const held = (line: PartMovement): PartMovement => {
    const rise = byLine.get(line.id);
    if (!rise) return line;
    const { reps, load } = rise;
    return {
      ...line,
      reps: reps?.to ?? line.reps,
      quantities: load ? line.quantities.map((q) => (q.unit === "kg" ? { ...q, value: load.to } : q)) : line.quantities,
    };
  };
  return {
    ...session,
    parts: session.parts.map((part) =>
      part.type === "accessory" ? { ...part, movements: part.movements.map(held) } : part,
    ),
  };
}
