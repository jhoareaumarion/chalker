import type { Decimal } from "../../src/rules/decimal";
import {
  newRunScore,
  RUN_BARS,
  RUN_SEARCH_RESTS,
  type RunAdjustment,
  type RunScore,
  type RunTile,
  runAdjust,
  runAdjustmentCode,
  runBarbellLoads,
  runBlocks,
  runCountOf,
  runLadder,
  runPlates,
  runScores,
  runSearchAdds,
  runSetRests,
  runWods,
} from "../../src/rules/run-model";
import type { Session } from "../../src/rules/session";
import { compare } from "../comparison/compare";
import { movementCatalogue, movements, newId } from "../comparison/made-up";
import { runWords } from "./run-words";

/** A score as the page of the site posts it. */
type Posted = Omit<RunScore, "timeMinutes" | "timeSeconds" | "lastRoundState"> & {
  timeMin: string | null;
  timeSec: string | null;
  lastRoundState: string | null;
};

type Input =
  | { rule: "constants" }
  | { rule: "show"; session: Session; restSeconds: number }
  | { rule: "adjust"; session: Session; kind: RunAdjustment }
  | { rule: "scores"; session: Session; done: number[]; scores: { position: number; score: Posted }[] }
  | { rule: "countOf"; tiles: RunTile[] };

const read = ({ timeMin, timeSec, lastRoundState, ...score }: Posted) => {
  const state = lastRoundState === "partial" || lastRoundState === "full" ? lastRoundState : null;
  const { rounds, extraReps, lastRound, outcome, repsMissing, totalReps } = score;
  const typed = { rounds, extraReps, lastRound, outcome, repsMissing, totalReps };
  return newRunScore({ ...typed, timeMinutes: timeMin, timeSeconds: timeSec, lastRoundState: state });
};

compare("run-models", (input: Input) => {
  switch (input.rule) {
    case "constants":
      return {
        bars: RUN_BARS,
        searchRests: RUN_SEARCH_RESTS,
        codes: (["lighten", "recover", "lightenWod"] as const).map(runAdjustmentCode),
      };
    case "show": {
      const blocks = runBlocks(input.session, movements, input.restSeconds, movementCatalogue);
      return {
        blocks: blocks.map(({ part, letter, steps, equipment }) => ({
          part: part.position,
          letter,
          rests: steps.map((s) => (s.kind === "rest" ? s.seconds : null)),
          equipment,
          adds: steps.map((s): readonly Decimal[] | null => runSearchAdds(s, movements, movementCatalogue)),
          ladders: steps.map((s) => runLadder(s, movementCatalogue)?.map((m) => m.name) ?? null),
          loads: runBarbellLoads(steps, movements, movementCatalogue),
        })),
        setRests: runSetRests(blocks),
        plates: RUN_BARS.map((bar) => runPlates(blocks, bar, movements, movementCatalogue)),
        wods: runWods(blocks, movements).map(({ part, ...wod }) => ({ part: part.position, ...wod })),
      };
    }
    case "adjust": {
      const { session, changes, replaced } = runAdjust(input.session, input.kind, movements, runWords, newId);
      return { session, changes: changes.map((c) => ({ ...c, part: c.part.position })), replaced };
    }
    case "scores": {
      const scores = new Map(input.scores.map(({ position, score }) => [position, read(score)]));
      const { scored, refused } = runScores(input.session, input.done, scores, movements, runWords, newId);
      const parts = [...scored]
        .sort(([a], [b]) => a - b)
        .map(([position, part]) => ({
          position,
          // A part that is not in a session yet has no id in the C#.
          part: { ...part, id: null },
        }));
      return { scored: parts, refused };
    }
    case "countOf":
      return input.tiles.map(runCountOf);
  }
});
