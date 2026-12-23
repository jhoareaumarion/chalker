import type { Decimal } from "./decimal";
import { movementKeyOf } from "./movement";
import type { QuantityUnit } from "./quantity";
import type { SkillSupport } from "./skill-catalogue";

// MovementCatalogue.cs: the data. Reading and checking the seed, and the other searches, come with #1074.

/** The muscles of a movement or of a session, by level: ids of muscles in display order. */
export interface MuscleLevels {
  readonly principal: readonly string[];
  readonly secondary: readonly string[];
  readonly support: readonly string[];
}

/** A movement of the seed. A lift has a family; another movement has a group. */
export interface SeedMovement {
  readonly name: string;
  readonly isLift: boolean;
  readonly family: string | null;
  readonly group: string | null;
  readonly muscles: MuscleLevels;
  readonly unit: QuantityUnit | null;
  readonly implements: readonly string[] | null;
  readonly isRest: boolean;
  /** The 1RM of a lift as a share of the one its family refers to. */
  readonly maxRatio: Decimal | null;
  /** The bar is dropped. */
  readonly drop: boolean;
  /** The key of its family of variants. */
  readonly variantOf: string | null;
  /** Works one joint. */
  readonly isolation: boolean;
  /** Moved fast. */
  readonly power: boolean;
  readonly techniqueLimited: boolean;
  /** The movement pattern of a lift. */
  readonly pattern: string | null;
  /** The key of its ladder of scaling, and its place there, from 1 for the easiest. */
  readonly ladder: string | null;
  readonly rung: number | null;
  /** "arm" or "leg" for a movement whose reps are those of each side. */
  readonly perSide: string | null;
  /** The patterns a lift contains besides its own. */
  readonly contains: readonly string[];
  readonly interferesWith: readonly ExplicitInterference[];
  /** The movements that raise the 1RM of a lift, the most useful first. */
  readonly supportedBy: readonly SkillSupport[];
}

/** A lift that another one interferes with by name; `level` is "strong" or "moderate". */
export interface ExplicitInterference {
  readonly lift: string | null;
  readonly level: string | null;
  readonly reason: string | null;
}

/** The movements of the seed: `newMovementCatalogue` makes one. */
export interface MovementCatalogue {
  readonly all: readonly SeedMovement[];
  readonly byKey: ReadonlyMap<string, SeedMovement>;
}

export const newMovementCatalogue = (movements: readonly SeedMovement[]): MovementCatalogue => ({
  all: movements,
  byKey: new Map(movements.map((m) => [movementKeyOf(m.name), m])),
});

/** The movement of the seed with this name key (`movementKeyOf`), if any. */
export const movementCatalogueFind = (catalogue: MovementCatalogue, nameKey: string): SeedMovement | null =>
  catalogue.byKey.get(nameKey) ?? null;

/** What the variants of one gesture share and no other movement has. */
export const seedMovementGesture = (movement: SeedMovement) =>
  movement.variantOf ?? `name:${movementKeyOf(movement.name)}`;

/** The unit a new quantity of this movement starts with. */
export const seedMovementDefaultUnit = (movement: SeedMovement): QuantityUnit | null =>
  movement.unit ?? (movement.isLift ? "kg" : null);
