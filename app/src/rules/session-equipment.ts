import type { Decimal } from "./decimal";
import { type Movements, movementIsSeeded } from "./movement";
import { type MovementCatalogue, movementCatalogueFind } from "./movement-catalogue";
import type { PartMovement, Session, SessionPart } from "./session";
import { type RunStep, sessionRunIsWod } from "./session-run";

// SessionEquipment.cs: what a planned Renfo or WOD needs, worked out from its movements and never stored.

/** An implement of the movement catalogue. A weighted one has its weight when the plan gives it, and how many of it. */
export interface Equipment {
  readonly implement: string;
  readonly count: number;
  readonly loadKg: Decimal | null;
}

const equipment = (implement: string, loadKg: Decimal | null = null, count = 1): Equipment => ({
  implement,
  count,
  loadKg,
});

/**
 * Everything the parts need, warm-up included, each item once, in the order of `implementNames`
 * (`MovementCatalogue.ImplementNames`): a dumbbell or a kettlebell per weight, one barbell with its heaviest load. A
 * lift is done with the barbell. Empty for a session that is neither a Renfo nor a WOD.
 */
export function sessionEquipmentFor(
  session: Session,
  movements: Movements,
  catalogue: MovementCatalogue,
  implementNames: readonly string[],
): readonly Equipment[] {
  if (!session.parts.some((p) => (p.type === "accessory" && !p.isWarmup) || sessionRunIsWod(p))) return [];
  return gathered(
    session.parts.flatMap((part) => neededByPart(part, movements, catalogue)),
    implementNames,
  );
}

/** What one part needs, each item once, in the same order. */
export const sessionEquipmentOf = (
  part: SessionPart,
  movements: Movements,
  catalogue: MovementCatalogue,
  implementNames: readonly string[],
): readonly Equipment[] => gathered(neededByPart(part, movements, catalogue), implementNames);

/** Whether a step of a run is done with the barbell, and so loaded with plates. */
export const sessionEquipmentUsesBar = (
  step: Pick<RunStep, "force" | "line">,
  movements: Movements,
  catalogue: MovementCatalogue,
): boolean =>
  step.force !== null ||
  (step.line !== null && neededByLine(step.line, movements, catalogue).some((e) => e.implement === "barbell"));

const neededByPart = (part: SessionPart, movements: Movements, catalogue: MovementCatalogue): readonly Equipment[] =>
  part.type === "strength"
    ? part.sets.map((s) => equipment("barbell", s.loadKg?.greaterThan(0) ? s.loadKg : null))
    : part.movements.flatMap((line) => neededByLine(line, movements, catalogue));

function neededByLine(line: PartMovement, movements: Movements, catalogue: MovementCatalogue): readonly Equipment[] {
  const movement = movements.get(line.movementId);
  if (!movement) return [];
  // An athlete's own movement has no implements, even under a name of the seed, until the seed completes it.
  const seed = movementIsSeeded(movement) ? movementCatalogueFind(catalogue, movement.nameKey) : null;
  const names = new Set(seed?.implements);
  if (movement.isLift) names.add("barbell");
  const load = line.quantities.find((q) => q.unit === "kg");
  return [...names].map((name) => {
    switch (name) {
      case "dumbbell":
      case "kettlebell":
        return equipment(name, load?.value, load?.pair ? 2 : 1);
      case "barbell":
        return equipment(name, load?.value);
      default:
        return equipment(name);
    }
  });
}

const gathered = (needed: readonly Equipment[], implementNames: readonly string[]): readonly Equipment[] =>
  implementNames.flatMap((name) => once(needed.filter((e) => e.implement === name)));

/** One implement, once per weight; a single bar, as plates are added to it. */
function once(items: readonly Equipment[]): readonly Equipment[] {
  const most = items.toSorted((a, b) => b.count - a.count);
  const weighted = most
    .flatMap((e) => (e.loadKg ? [{ ...e, loadKg: e.loadKg }] : []))
    .toSorted((a, b) => a.loadKg.compare(b.loadKg));
  if (weighted.length === 0) return most.slice(0, 1);
  if (items[0]?.implement === "barbell") return weighted.slice(-1);
  return weighted.filter((e, i) => !weighted[i - 1]?.loadKg.equals(e.loadKg));
}
