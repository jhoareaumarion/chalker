import { expect, it } from "vitest";
import {
  amrapPartHasBuyIn,
  amrapPartIsMaxReps,
  emomPartInTurn,
  emomPartShowsIntervals,
  emomPartTotalSeconds,
  type PartLine,
  partMovementCount,
  partMovementCountedUnit,
  partMovementOrderedQuantities,
  type Session,
  type SessionPart,
  sessionPartBlocks,
  sessionPartCanBeWarmup,
  sessionPartHasScore,
  sessionPartLines,
  sessionPartRoundsOf,
  strengthPartGroupedSets,
  strengthPartHeaviest,
  strengthPartLiftIds,
  strengthPartSetsOf,
} from "../../src/rules/session";
import { sessionRunIsWod } from "../../src/rules/session-run";
import { compare } from "../comparison/compare";
import * as madeUp from "../comparison/made-up";

const ids = (line: PartLine) => line.map((set) => set.id);

compare("sessions", ({ session }: { session: Session }) =>
  session.parts.map((part) => ({
    lines: sessionPartLines(part).map(ids),
    blocks: sessionPartBlocks(part).map(({ rounds, lines }) => ({ rounds, lines: lines.map(ids) })),
    canBeWarmup: sessionPartCanBeWarmup(part),
    hasScore: sessionPartHasScore(part),
    isWod: sessionRunIsWod(part),
    sets: part.movements.map((set) => ({
      rounds: sessionPartRoundsOf(part, set),
      quantities: partMovementOrderedQuantities(set).map((q) => q.unit),
      count: partMovementCount(set.reps, set.quantities),
      countedUnit: partMovementCountedUnit(set.quantities),
    })),
    own: own(part),
  })),
);

function own(part: SessionPart) {
  switch (part.type) {
    case "amrap":
      return { hasBuyIn: amrapPartHasBuyIn(part), isMaxReps: amrapPartIsMaxReps(part) };
    case "emom":
      return {
        totalSeconds: emomPartTotalSeconds(part),
        inTurn: emomPartInTurn(part),
        showsIntervals: emomPartShowsIntervals(part),
      };
    case "strength":
      return {
        heaviest: strengthPartHeaviest(part),
        lifts: strengthPartLiftIds(part).map((id) => ({
          id,
          sets: strengthPartSetsOf(part, id).map((s) => s.id),
          groups: strengthPartGroupedSets(part, id, true, true),
          withoutWarmups: strengthPartGroupedSets(part, id, false, true),
        })),
      };
    default:
      return null;
  }
}

it("the builder makes the same shapes as the C#", () => {
  const shape = (part: SessionPart) => Object.keys(part).sort();
  const { accessory, amrap, emom, forTime, freeForm, line, quantity, rest, restLine, set, strength } = madeUp;
  const built = madeUp.session("2026-12-10", [
    freeForm("Mobilité"),
    strength([set("Back squat", 5, "82.5")]),
    rest(180),
    amrap(720, [line("Row erg", [null], [quantity("cal", "12.5")])]),
    forTime(900, []),
    emom(60, 10, []),
    accessory([line("DB Row", [12, 10]), restLine(60, 90)]),
  ]);
  const written = madeUp.sessions.get("Every type of part") as Session;
  expect(Object.keys(built).sort()).toEqual(Object.keys(written).sort());
  expect(built.parts.map((p) => [p.type, p.position, shape(p)])).toEqual(
    written.parts.map((p) => [p.type, p.position, shape(p)]),
  );
  const keys = (parts: readonly SessionPart[]) => {
    const line = parts.flatMap((p) => p.movements).find((m) => m.quantities.length > 0);
    const lift = parts.flatMap((p) => (p.type === "strength" ? p.sets : []))[0];
    return [line, line?.quantities[0], lift].map((o) => Object.keys(o ?? {}).sort());
  };
  expect(keys(built.parts)).toEqual(keys(written.parts));
  expect(built.parts[6]?.movements.map((m) => [m.position, m.setPosition, m.reps, m.restSeconds])).toEqual([
    [0, 0, 12, null],
    [0, 1, 10, null],
    [1, 0, null, 60],
    [1, 1, null, 90],
  ]);
});
