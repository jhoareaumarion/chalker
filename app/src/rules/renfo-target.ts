import type { PlanText, PlanTextKey } from "./plan-text";

// The target of a movement of a proposed Renfo, read from what its part says (#1368). `planTarget` (plan-proposal.ts)
// wrote it with the same texts: nothing else tells a proposed Renfo from one the athlete typed.

/** The reps every set aims at. */
export interface RepsTarget {
  readonly minReps: number;
  readonly maxReps: number;
}

/** The texts that name their movement, then those for all the others. */
const NAMED: readonly PlanTextKey[] = ["Plan.Part.Reps.Best", "Plan.Part.Reps.Far", "Plan.Part.Reps.Own"];
const USUAL: PlanTextKey = "Plan.Part.Reps";

// Characters that no text has, in the place of the numbers.
const [LEAST, MOST] = ["\u{E000}", "\u{E001}"];

const escaped = (text: string) => text.replace(/[\\^$.*+?()[\]{}|]/g, "\\$&");

function targetsIn(description: string, written: string): readonly RepsTarget[] {
  const pattern = escaped(written).replace(LEAST, "(\\d+)").replace(MOST, "(\\d+)");
  return [...description.matchAll(new RegExp(pattern, "g"))].map(([, least, most]) => ({
    minReps: Number(least),
    maxReps: Number(most),
  }));
}

/**
 * The target of a movement planned for these reps; null for a part that says none, as one the athlete typed or whose text
 * they wrote again. A part of two types says two: the reps planned tell which one is its.
 */
export function renfoTargetOf(
  description: string | null,
  movement: string,
  reps: number,
  text: PlanText,
): RepsTarget | null {
  if (description === null) return null;
  const [own] = NAMED.flatMap((key) => targetsIn(description, text(key, movement, LEAST, MOST)));
  if (own) return own;
  const usual = targetsIn(description, text(USUAL, LEAST, MOST));
  return usual.find((t) => t.minReps <= reps && reps <= t.maxReps) ?? (usual.length === 1 ? (usual[0] ?? null) : null);
}
