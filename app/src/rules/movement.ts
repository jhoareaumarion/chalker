import { toLowerInvariant, trim } from "./strings";

// Movement.cs: the data and its key.

/** An entry of the shared catalogue of movements. A lift is a movement with `isLift` set. */
export interface Movement {
  readonly id: string;
  /** Displayed as entered, in English. */
  readonly name: string;
  /** The name trimmed and in lower case (`movementKeyOf`): unique across all movements. */
  readonly nameKey: string;
  readonly isLift: boolean;
  /** Null for a movement of the seed. */
  readonly createdByAthleteId: string | null;
  readonly createdAt: string;
  /** When the seed took in a movement an athlete added; null for any other. */
  readonly completedAt: string | null;
  readonly completionNotifiedAt: string | null;
  readonly completionSeenAt: string | null;
}

/**
 * The movements by id. A line or a set holds the id of its movement only; a rule that needs its name takes this right
 * after the session or the part, where the C# reads `line.Movement` or `set.Lift`. A movement that is missing is one
 * the C# has not loaded: null.
 */
export type Movements = ReadonlyMap<string, Movement>;

/** The key of a name, by which the catalogues find a movement. */
export const movementKeyOf = (name: string) => toLowerInvariant(trim(name));

/** The seed holds it, from the start or since: only then does the catalogue give its family, muscles and implements. */
export const movementIsSeeded = (movement: Movement) =>
  movement.createdByAthleteId === null || movement.completedAt !== null;
