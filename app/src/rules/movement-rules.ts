import { trim } from "./strings";

// Movement.cs, the rest: what a name may be.

export const MOVEMENT_NAME_MIN_LENGTH = 2;
export const MOVEMENT_NAME_MAX_LENGTH = 60;

export function movementIsValidName(name: string | null): boolean {
  if (name === null) return false;
  const { length } = trim(name);
  return length >= MOVEMENT_NAME_MIN_LENGTH && length <= MOVEMENT_NAME_MAX_LENGTH;
}
