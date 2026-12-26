import type { MaxUnit } from "../../rules/session";
import { texts } from "./source";

// The score of an AMRAP whose rounds are a movement in max, typed in the entry and at the end of a run.

/** A max of calories or metres: its score has words of its own. */
export const isCounted = (max: MaxUnit | null): max is "cal" | "m" => max === "cal" || max === "m";

/** What is wrong with the score of a movement in max: `said` speaks of rounds and reps. */
export const maxScoreError = (max: MaxUnit | null, score: string, said: string) =>
  isCounted(max) ? texts(score.trim() === "" ? "Steps.Score.Max.Required" : "Steps.Score.Max.Invalid") : said;
