// ADR 0071, section 4, in the app only: the movements counted in reps or in metres, with a load beside either. The seed
// cannot say it, as it refuses a key that the site does not know.

const METRES_FIRST = ["Farmer carry", "DB Farmer carry", "KB Farmer carry", "Handstand walk"];

const REPS_FIRST = ["Walking lunge", "Front rack lunge", "Overhead lunge"].flatMap((name) => [
  name,
  `DB ${name}`,
  `KB ${name}`,
]);

/** What such a movement is counted in, the first choice first; null for any other. */
export function metresChoiceOf(name: string | undefined): readonly ["m", "reps"] | readonly ["reps", "m"] | null {
  if (name === undefined) return null;
  if (METRES_FIRST.includes(name)) return ["m", "reps"];
  return REPS_FIRST.includes(name) ? ["reps", "m"] : null;
}
