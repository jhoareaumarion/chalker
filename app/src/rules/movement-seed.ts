import { type Movement, movementIsSeeded, movementKeyOf } from "./movement";
import type { MovementAliases } from "./movement-aliases";
import { type MovementCatalogue, movementCatalogueFind, type SeedMovement } from "./movement-catalogue";
import { movementMatcherFind, newMovementChoices } from "./movement-choices";
import { compareText } from "./strings";

// MovementSeed.cs (Chalker.Web): what the catalogue of a new version does to the movements already there. The site
// completes by the name only; the app has one athlete, so that it can also take the other names of a movement.

/**
 * The movement of the seed that a name stands for, or null: as the site reads a name on a whiteboard, its own name then
 * an alias with one meaning, whatever the accents, hyphens, spaces, capitals and plural.
 */
export function movementSeedTargets(
  catalogue: MovementCatalogue,
  aliases: MovementAliases,
): (name: string) => SeedMovement | null {
  const choices = newMovementChoices(
    catalogue.all.map(
      ({ name, isLift }): Movement => ({
        id: movementKeyOf(name),
        name,
        nameKey: movementKeyOf(name),
        isLift,
        createdByAthleteId: null,
        createdAt: "",
        completedAt: null,
        completionNotifiedAt: null,
        completionSeenAt: null,
      }),
    ),
    catalogue,
  );
  return (name) => {
    const found = movementMatcherFind(name, choices, aliases);
    return found && movementCatalogueFind(catalogue, found.id);
  };
}

export interface MovementSeedResult {
  /** The movements that change, each with the id it had. */
  readonly changed: readonly Movement[];
  /** Two movements that are one: what names `from` names `into` from now on, and `from` goes. */
  readonly merged: readonly { readonly from: string; readonly into: string }[];
  /** The movements of the seed that are not there yet. */
  readonly missing: readonly SeedMovement[];
}

/**
 * A movement the seed holds by its name is completed (ADR 0040). One whose name the seed does not hold, but which stands
 * for a movement of the seed, takes its name and keeps its id, or is merged into the movement that has that name: one
 * the athlete added, or one of a former seed. A lift and another movement are never the same one.
 */
export function movementSeedApply(
  movements: readonly Movement[],
  catalogue: MovementCatalogue,
  aliases: MovementAliases,
  now: string,
): MovementSeedResult {
  const completed = (m: Movement) => (movementIsSeeded(m) ? m : { ...m, completedAt: now });
  const byKey = new Map(movements.map((m) => [m.nameKey, m]));
  const changed: Movement[] = [];
  const merged: { from: string; into: string }[] = [];
  const unnamed: Movement[] = [];

  for (const movement of movements) {
    const seed = movementCatalogueFind(catalogue, movement.nameKey);
    if (!seed) unnamed.push(movement);
    else if (seed.isLift === movement.isLift && !movementIsSeeded(movement)) changed.push(completed(movement));
  }

  const target = movementSeedTargets(catalogue, aliases);
  // A movement of a former seed first, then the oldest: the one that keeps its id when several are one.
  unnamed.sort(
    (a, b) =>
      Number(a.createdByAthleteId !== null) - Number(b.createdByAthleteId !== null) ||
      compareText(a.createdAt, b.createdAt) ||
      compareText(a.id, b.id),
  );
  for (const movement of unnamed) {
    const seed = target(movement.name);
    if (!seed || seed.isLift !== movement.isLift) continue;
    const nameKey = movementKeyOf(seed.name);
    const holder = byKey.get(nameKey);
    if (!holder) {
      const renamed = completed({ ...movement, name: seed.name, nameKey });
      byKey.set(nameKey, renamed);
      changed.push(renamed);
    } else if (holder.isLift === movement.isLift) {
      merged.push({ from: movement.id, into: holder.id });
    }
  }

  return { changed, merged, missing: catalogue.all.filter((m) => !byKey.has(movementKeyOf(m.name))) };
}
