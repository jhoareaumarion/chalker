import { movementKeyOf } from "./movement";
import type { ExplicitInterference, SeedMovement } from "./movement-catalogue";
import { compareText } from "./strings";

// LiftInterference.cs: whether two lifts interfere when maxed in one session, and why (ADR 0045). The levels are an
// ordering by similarity of movement, not a measured loss.

/** Related movements, or the same movement or one that the other contains. */
export type InterferenceLevel = "moderate" | "strong";

export interface Interference {
  readonly level: InterferenceLevel;
  /** The key of a text: "same-squat", "contains-squat", "related-squat-hinge", "leg-drive"... */
  readonly reason: string;
  /** The lift that contains the pattern of the other. */
  readonly container: string | null;
}

/** The reasons an explicit pair of the seed may give. */
export const LIFT_INTERFERENCE_EXPLICIT_REASONS: readonly string[] = ["leg-drive", "overhead-squat-position"];

/** The related patterns, in the order of their names. */
const RELATED: ReadonlyMap<string, string> = new Map([
  ["hinge squat", "related-squat-hinge"],
  ["clean squat", "related-squat-pull"],
  ["snatch squat", "related-squat-pull"],
  ["clean hinge", "related-hinge-pull"],
  ["hinge snatch", "related-hinge-pull"],
  ["clean snatch", "related-clean-snatch"],
  ["jerk overhead-press", "related-press-jerk"],
  ["horizontal-press overhead-press", "related-press-bench"],
]);

/** The interference of two lifts, by the strongest rule; null for none, or for a lift without a pattern. */
export function liftInterferenceBetween(a: SeedMovement, b: SeedMovement): Interference | null {
  if (a.pattern === null || b.pattern === null || movementKeyOf(a.name) === movementKeyOf(b.name)) return null;

  if (a.pattern === b.pattern) return { level: "strong", reason: `same-${a.pattern}`, container: null };
  if (b.contains.includes(a.pattern)) {
    return { level: "strong", reason: `contains-${a.pattern}`, container: b.name };
  }
  if (a.contains.includes(b.pattern)) {
    return { level: "strong", reason: `contains-${b.pattern}`, container: a.name };
  }

  const named = namedBy(a, b) ?? namedBy(b, a);
  if (named?.level === "strong") return { level: "strong", reason: named.reason ?? "", container: null };

  const reason = RELATED.get([a.pattern, b.pattern].sort(compareText).join(" ")) ?? named?.reason ?? null;
  return reason === null ? null : { level: "moderate", reason, container: null };
}

const namedBy = (lift: SeedMovement, other: SeedMovement): ExplicitInterference | undefined =>
  lift.interferesWith.find((pair) => movementKeyOf(pair.lift ?? "") === movementKeyOf(other.name));
