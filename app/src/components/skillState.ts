import type { IconName } from "./Icon";

/** Where an athlete stands on a skill, from the first to the last. */
export type SkillState = "locked" | "available" | "first" | "progress" | "achieved";

/** The states drawn with an icon; the others show the reps of the best set. */
export const skillStateIcons: Partial<Record<SkillState, IconName>> = {
  locked: "i-lock",
  available: "i-target",
  achieved: "i-check",
};
