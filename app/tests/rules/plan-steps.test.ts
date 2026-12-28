import { expect, it } from "vitest";
import { catalogues } from "../../src/catalogues";
import { newAthlete } from "../../src/rules/athlete";
import { movementChoicesFind, newMovementChoices } from "../../src/rules/movement-choices";
import { newSessionRecord } from "../../src/rules/new-session";
import { placeCatalogueFindArea } from "../../src/rules/place-catalogue-rules";
import { type Plan, planForSkills } from "../../src/rules/plan-proposal";
import { planStepsIsChanged, planStepsIsDrawn, planStepsMove, planStepsOf } from "../../src/rules/plan-steps";
import type { RepMaxRecord } from "../../src/rules/rep-max-record";
import type { StepsLine, StepsPart } from "../../src/rules/session-steps";
import { newSkillProgress } from "../../src/rules/skill-progress";
import { stepsEntryRead } from "../../src/rules/steps-draft";
import {
  newStepsProposalEntry,
  stepsEntryIsChanged,
  stepsEntryIsPast,
  stepsNext,
  stepsWithPart,
} from "../../src/rules/steps-flow";
import { stepsPartForms } from "../../src/rules/steps-rules";
import { planTexts } from "../../src/texts/texts";
import {
  benchmarkCatalogue,
  movement,
  movementCatalogue,
  movements,
  newId,
  placeCatalogue,
  record,
  skillCatalogue,
} from "../comparison/made-up";

// A proposed Renfo as the entry holds it (Plan.cshtml.cs, steps-edit.js), and another movement on one of its lines.

const today = "2026-12-24";
const time = { now: "2026-12-24T17:30:00Z", localNow: "2026-12-24T18:30:00" };
const choices = newMovementChoices(movements.values(), movementCatalogue);
const data = {
  choices,
  benchmarks: benchmarkCatalogue,
  source: {
    movement: (id: string) => movementChoicesFind(choices, id),
    figure: () => "",
    max: () => ({ max: "", estimated: false }),
    attempt: () => null,
  },
};

function planOf(skills: readonly string[], area = "mvp-floor", records: readonly RepMaxRecord[] = []): Plan {
  const plan = planForSkills(
    {
      data: { catalogue: movementCatalogue, movements, records, history: [], today },
      choices,
      tree: skillCatalogue,
      progress: newSkillProgress(skillCatalogue, {}),
      athlete: newAthlete(),
      warmupEnabled: true,
      text: planTexts,
    },
    skills,
    {},
    placeCatalogueFindArea(placeCatalogue, area),
  );
  if (!plan) throw new Error("No plan");
  return plan;
}
function proposed(plan: Plan): readonly StepsPart[] {
  const parts = planStepsOf(plan, data, time, newId)?.parts;
  if (!parts || parts.length === 0) throw new Error("Nothing proposed");
  return parts;
}
const linesOf = (part: StepsPart | undefined) =>
  (part?.blocks ?? []).flatMap(({ lines }) => lines) as readonly StepsLine[];
const plan = planOf(["ring-row"]);
const parts = proposed(plan);
const index = parts.findIndex(planStepsIsDrawn);
const at = { part: index, block: 0, line: 0 };
const move = (next: Parameters<typeof planStepsMove>[3], from = parts, where = at, of = plan) =>
  planStepsMove(of, from, where, next, data, time);
const drawn = (part: ReturnType<typeof move>) => {
  if (part === null || part === "nothing") throw new Error(`${part}`);
  return part;
};
const entry = newStepsProposalEntry(parts, "Renfo Skill", "/sessions/plan/skills/ring-row/mvp-floor/base", {
  skills: ["ring-row"],
  types: plan.types,
  lifts: [],
  area: "mvp-floor",
  day: today,
  summary: { minutes: 40, warmupMinutes: 10, movements: 4 },
});

it("the movements of the Renfo can be drawn, not those of the warm-up nor the rests", () => {
  expect(parts.filter((part) => part.warm).some(planStepsIsDrawn)).toBe(false);
  expect(index).toBeGreaterThan(0);
  expect(
    linesOf(parts[index]).map(({ rests, proposed: marked }) => marked === !rests || (rests && !marked)),
  ).not.toContain(false);
  expect(parts.some(planStepsIsChanged)).toBe(false);
});

it("nothing is proposed for a skill that nothing trains in this place", () => {
  expect(planStepsOf(planOf(["rope-foot-lock"], "home"), data, time, newId)).toEqual({ parts: [], summary: null });
});

it("a draw changes one line, keeps its reps, and gives no movement that is in the session", () => {
  const part = drawn(move(() => 0));
  const [before, after] = [linesOf(parts[index]), linesOf(part)];
  expect(after).toHaveLength(before.length);
  expect(parts.flatMap(linesOf).map(({ id }) => id)).not.toContain(after[0]?.id);
  expect(after.slice(1).map(({ id }) => id)).toEqual(before.slice(1).map(({ id }) => id));
  expect(after[0]?.proposed).toBe(true);
  expect(part.proposed?.drawn).toEqual([before[0]?.name]);
  expect(planStepsIsChanged(part)).toBe(true);
});

it("a movement that is chosen has the reps and the load that the proposal would give it", () => {
  const lifted = planOf(["ring-row"], "mvp-floor", [record("Bench press", 1, 100, "2026-12-01")]);
  const part = drawn(move(movement("Pendlay row").id, proposed(lifted), at, lifted));
  expect(linesOf(part)[0]).toMatchObject({ name: "Pendlay row", n: "5" });
  // Force, once there is a 1RM: 85 % of the 85 kg that 100 kg on the bench give a row, to the nearest 2.5 kg.
  expect(stepsPartForms([part], true)[0]?.qty[0]).toMatchObject({ unit: "kg", value: "72,5" });
});

it("a movement that the catalogue lacks is named, and added when the session is saved", () => {
  const part = drawn(move("new:Planche sur sable"));
  expect(linesOf(part)[0]).toMatchObject({ name: "Planche sur sable", id: "new:Planche sur sable", proposed: true });
  // Another line is changed after it.
  const [, second] = linesOf(part);
  expect(second?.rests).toBeFalsy();
  const twice = drawn(
    move(
      () => 0,
      parts.map((p, i) => (i === index ? part : p)),
      { ...at, line: 1 },
    ),
  );
  expect(linesOf(twice)[0]?.id).toBe("new:Planche sur sable");
});

it.each([
  ["the warm-up", { ...at, part: 0 }],
  ["a rest", { ...at, line: linesOf(parts[index]).findIndex(({ rests }) => rests) }],
  ["a line that is not there", { ...at, line: 99 }],
  ["a part that is not there", { ...at, part: 99 }],
])("%s does not change", (_, where) => {
  expect(move(() => 0, parts, where)).toBeNull();
});

it("a movement that is gone is not chosen", () => {
  expect(move("gone")).toBeNull();
});

it("a draft keeps what was drawn, the day it was made", () => {
  const changed = stepsWithPart(entry, index, () => drawn(move(() => 0)));
  expect(stepsEntryRead(JSON.stringify(changed), choices, catalogues.aliases)).toEqual(changed);
  expect(stepsEntryIsChanged(entry, entry)).toBe(false);
  expect(stepsEntryIsChanged(changed, entry)).toBe(true);
  expect(stepsEntryIsPast(changed, today)).toBe(false);
  expect(stepsEntryIsPast(changed, "2026-12-25")).toBe(true);
});

it("the page of a part leads back to the summary", () => {
  expect(stepsNext({ ...entry, at: { step: "part", part: index } }, true)).toEqual({ step: "summary", part: 0 });
});

it("it is saved as a plan of today, with what it is for", () => {
  const { recorded } = newSessionRecord(
    {
      performed: "2026-12-24T18:30",
      notes: "",
      rpe: null,
      parts: stepsPartForms(entry.parts, true),
      proposal: entry.proposal,
    },
    {
      movements,
      catalogue: movementCatalogue,
      benchmarks: benchmarkCatalogue,
      athlete: newAthlete(),
      athleteId: "athlete",
      records: [],
    },
    time.now,
    "2026-12-24T19:45:00",
    newId,
  );
  expect(recorded?.session).toMatchObject({ isPlanned: true, areaKey: "mvp-floor", rpe: null });
  expect(recorded?.added).toEqual([]);
});
