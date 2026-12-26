import { movementKeyOf } from "./movement";
import { type MovementCatalogue, movementCatalogueFind, type SeedMovement } from "./movement-catalogue";
import { type TrainingArea, trainingAreaAllows } from "./place-catalogue";

// WarmupMovements.cs: the movements that warm up given muscles, from the list the owner approved.

/** Movements that get the whole body going: one opens every warm-up. */
export const WARMUP_MOVEMENTS_GENERAL: readonly string[] = ["Run", "Row erg", "Ski erg", "Echo bike", "Inchworm"];

/** Light movements, chosen for the muscles they work. */
export const WARMUP_MOVEMENTS_TARGETED: readonly string[] = [
  "Ring row",
  "Dead hang",
  "Scap pull-up",
  "Band pull-apart",
  "Push-up",
  "Knee push-up",
  "Scap push-up",
  "PVC pass-through",
  "Plank",
  "Hollow hold",
  "Arch hold",
  "Dead bug",
  "Air squat",
  "Walking lunge",
  "Glute bridge",
  "Cossack squat",
  "Wrist circles",
];

/**
 * One general movement, then as few targeted ones as a greedy choice finds to work every muscle. A movement works its
 * principal muscles; a muscle that is principal in no targeted movement also counts where it is secondary. The general
 * movement is the one that works the most of what no targeted movement reaches, then the most muscles; ties keep the
 * order of the lists. With an area, only movements that can be done there are chosen; `can` leaves targeted movements
 * out, those the athlete has not unlocked (ADR 0074, in the app only).
 */
export function warmupMovementsFor(
  muscles: readonly string[],
  catalogue: MovementCatalogue,
  area: TrainingArea | null = null,
  can: (movement: SeedMovement) => boolean = () => true,
): readonly string[] {
  const seed = (name: string) => {
    const movement = movementCatalogueFind(catalogue, movementKeyOf(name));
    if (!movement) throw new RangeError(`"${name}" is not in the seed`);
    return movement;
  };
  const here = (names: readonly string[]) => names.filter((n) => area === null || trainingAreaAllows(area, seed(n)));
  const targeted = here(WARMUP_MOVEMENTS_TARGETED).filter((n) => can(seed(n)));

  const left = new Set(muscles);
  const principal = new Set(targeted.flatMap((n) => seed(n).muscles.principal));
  const neverPrincipal = new Set([...left].filter((m) => !principal.has(m)));
  const works = (name: string) => {
    const levels = seed(name).muscles;
    return [...levels.principal, ...levels.secondary.filter((m) => neverPrincipal.has(m))];
  };
  const count = (name: string, among: ReadonlySet<string>) => works(name).filter((m) => among.has(m)).length;

  const reached = new Set(targeted.flatMap(works));
  const unreached = new Set([...neverPrincipal].filter((m) => !reached.has(m)));
  // `sort` keeps equal ones in their order: the first is that of MaxBy.
  const chosen = here(WARMUP_MOVEMENTS_GENERAL)
    .toSorted((a, b) => count(b, unreached) - count(a, unreached) || count(b, left) - count(a, left))
    .slice(0, 1);
  for (;;) {
    const [best] = targeted.toSorted((a, b) => count(b, left) - count(a, left));
    if (best === undefined || count(best, left) === 0) return chosen;
    chosen.push(best);
    for (const muscle of works(best)) left.delete(muscle);
  }
}
