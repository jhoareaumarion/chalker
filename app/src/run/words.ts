import type { RunWords } from "../rules/run-words";
import { partWords } from "../screens/sessions/words";
import { planTexts, runTexts } from "../texts/texts";

/** What the rules write a run with. */
export const runWords: RunWords = { ...partWords, run: runTexts, plan: planTexts };
