import type { PrescriptionDifference } from "../../src/rules/benchmark-prescription";
import type { Decimal } from "../../src/rules/decimal";
import { movementTilesNames, movementTilesOf, type TileSet } from "../../src/rules/movement-tiles";
import { setEffortPercentOfMax, setEffortZone } from "../../src/rules/one-rep-maxes";
import {
  type PartText,
  partTextContents,
  partTextCopied,
  partTextDuration,
  partTextHeadings,
  partTextIntervals,
  partTextLoaded,
  partTextMinutes,
  partTextNames,
  partTextRenfoName,
  partTextScore,
  partTextTitle,
  partTextType,
} from "../../src/rules/part-text";
import { type Session, sessionPartLines } from "../../src/rules/session";
import { sessionSummaryOf } from "../../src/rules/session-summary";
import { partTexts, skillsetName } from "../../src/texts/texts";
import { compare } from "../comparison/compare";
import { benchmarkCatalogue, movementCatalogue, movements, skillCatalogue } from "../comparison/made-up";

interface Input {
  session: Session;
  warmups: boolean;
  changes: PrescriptionDifference[] | null;
  /** The 1RM of some of the movements. */
  maxes: Record<string, Decimal>;
}

compare("part-texts", (input: Input | { seconds: number[] }) => {
  if ("seconds" in input)
    return input.seconds.map((s) => ({ duration: partTextDuration(s), minutes: partTextMinutes(s) }));
  const { session, warmups, changes, maxes } = input;
  const words: PartText = {
    text: partTexts,
    skillsetName,
    warmupEnabled: warmups,
    asSite: true,
    skills: skillCatalogue,
    benchmarks: benchmarkCatalogue,
    movements: movementCatalogue,
  };
  // What SetEffortView.Of works out.
  const effortOf = ({ movementId, reps, loadKg }: TileSet) => {
    const max = maxes[movementId];
    const percent = max && setEffortPercentOfMax(loadKg, max);
    const zone = max && setEffortZone(reps, loadKg, max);
    return percent && zone ? { percent: percent.round(0, "awayFromZero").toInteger(), zone } : null;
  };
  const parts = session.parts.toSorted((a, b) => a.position - b.position);
  const lifts = session.plannedLifts.map((id) => movements.get(id)?.name ?? "");
  return {
    copied: partTextCopied(words, session, movements, () => changes),
    renfo: partTextRenfoName(words, session.plannedSkills, lifts),
    types: partTextNames(words, session.plannedSkills, lifts, parts, (part) => partTextType(words, part)),
    summary: sessionSummaryOf(session, movements, "dddd d MMMM yyyy", words),
    figures: movementTilesNames(parts, movements),
    parts: parts.map((part) => ({
      title: partTextTitle(words, part),
      score: partTextScore(words, part, movements),
      contents: partTextContents(words, part, movements),
      headings: [...partTextHeadings(words, part)].map(([at, title]) => ({ at, title })),
      cut: partTextIntervals(part),
      loaded: sessionPartLines(part).map(partTextLoaded),
      tiles: movementTilesOf(part, movements, effortOf, words, changes),
    })),
  };
});
