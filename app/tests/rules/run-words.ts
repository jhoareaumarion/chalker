import type { RunWords } from "../../src/rules/run-words";
import { partTexts, runTexts, skillsetName } from "../../src/texts/texts";
import { benchmarkCatalogue, movementCatalogue, skillCatalogue } from "../comparison/made-up";

/** The words of a run in French, as the app gives them to its rules. */
export const runWords: RunWords = {
  text: partTexts,
  run: runTexts,
  skillsetName,
  warmupEnabled: true,
  skills: skillCatalogue,
  benchmarks: benchmarkCatalogue,
  movements: movementCatalogue,
};
