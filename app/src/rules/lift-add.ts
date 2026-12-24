import { type Movement, movementKeyOf } from "./movement";
import type { MovementAliases } from "./movement-aliases";
import type { MovementCatalogue } from "./movement-catalogue";
import { type MovementChoice, movementMatcherFind, newMovementChoices } from "./movement-choices";
import { movementIsValidName } from "./movement-rules";
import { trim } from "./strings";

// Lifts/Index.cshtml.cs, « Il manque un lift ? ». The site refuses a name that a movement already has, lift or not; the
// app, where the athlete cannot ask the group, also refuses the other spellings and names that `movementMatcherFind`
// knows.

export type LiftAddition =
  | { readonly added: Movement }
  | { readonly error: "length" }
  | { readonly error: "duplicate"; readonly existing: MovementChoice };

export function liftAdditionOf(
  typed: string,
  movements: Iterable<Movement>,
  catalogue: MovementCatalogue,
  aliases: MovementAliases,
  athleteId: string,
  now: string,
  newId: () => string,
): LiftAddition {
  const name = trim(typed);
  if (!movementIsValidName(name)) return { error: "length" };
  const existing = movementMatcherFind(name, newMovementChoices(movements, catalogue), aliases);
  if (existing) return { error: "duplicate", existing };
  return {
    added: {
      id: newId(),
      name,
      nameKey: movementKeyOf(name),
      isLift: true,
      createdByAthleteId: athleteId,
      createdAt: now,
      completedAt: null,
      completionNotifiedAt: null,
      completionSeenAt: null,
    },
  };
}
