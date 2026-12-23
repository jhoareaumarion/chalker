import { expect, it } from "vitest";
import type { Movement, Movements } from "../../src/rules/movement";
import type { AccessoryPart, Session } from "../../src/rules/session";
import type { RunStep } from "../../src/rules/session-run";
import { sessionRunPaced, sessionRunSteps } from "../../src/rules/session-run-steps";
import { compare } from "../comparison/compare";
import {
  accessory,
  amrap,
  emom,
  forTime,
  freeForm,
  line,
  movement,
  movements,
  quantity,
  restLine,
  session,
  sessions,
  set,
  strength,
} from "../comparison/made-up";

interface Input {
  session: Session;
  restSeconds: number | null;
  rests: { position: number; rests: number[] }[] | null;
  added: Movement[];
}

compare("session-run-steps", ({ session, restSeconds, rests, added }: Input) => {
  const known: Movements = new Map([...movements, ...added.map((m) => [m.id, m] as const)]);
  const paced = sessionRunPaced(
    session,
    known,
    restSeconds ?? undefined,
    rests ? (part) => rests.find((r) => r.position === part.position)?.rests ?? null : undefined,
  );
  return { steps: sessionRunSteps(session, known).map(told), paced: paced.map(told) };
});

/** A step as the C# writes it: its part, line and Force set by their position, and every other property as it is. */
const told = (step: RunStep) => ({
  ...step,
  part: step.part.position,
  line: step.line && { position: step.line.position, setPosition: step.line.setPosition },
  force: step.force?.position ?? null,
});

it("the part, the line and the set of a step are the objects of the session", () => {
  for (const [name, made] of sessions) {
    for (const { part, line, force } of sessionRunPaced(made, movements)) {
      expect(made.parts.includes(part), name).toBe(true);
      if (line) expect(part.movements.includes(line), name).toBe(true);
      if (force) expect(part.type === "strength" && part.sets.includes(force), name).toBe(true);
    }
  }
});

// The tests of SessionRunTests.cs and RunWodTests.cs about the steps.

const superset = (times = 3): AccessoryPart =>
  accessory(
    [line("Pendlay row", [12], [quantity("kg", 20)]), line("Plank", [null], [quantity("second", 30)]), restLine(90)],
    {
      times,
    },
  );

const plan = (...parts: Session["parts"]) => session("2026-12-05", parts, { isPlanned: true });

it("a part done several times repeats its round without a closing rest", () => {
  const steps = sessionRunSteps(plan(superset()), movements);

  expect(steps.map((s) => s.kind)).toEqual(["set", "timed", "rest", "set", "timed", "rest", "set", "timed"]);
  expect(steps.map((s) => s.round)).toEqual([1, 1, 1, 2, 2, 2, 3, 3]);
  expect(steps[0]).toMatchObject({ reps: 12, loadKg: quantity("kg", 20).value, loadable: true });
  expect(steps[1]?.seconds).toBe(30);
});

it("each set of a rest line is a rest of every round", () => {
  const steps = sessionRunSteps(
    plan(accessory([line("Pendlay row", [12]), restLine(60, 90, 120)], { times: 2 })),
    movements,
  );

  expect(steps.map((s) => [s.kind, s.round, s.seconds])).toEqual([
    ["set", 1, null],
    ["rest", 1, 60],
    ["rest", 1, 90],
    ["rest", 1, 120],
    ["set", 2, null],
  ]);
});

const setsOf = (name: string, count: number) => line(name, Array(count).fill(12));
const restsOf = (count: number) => restLine(...Array<number>(count).fill(60));

it.each([
  ["R-R-R-H-H-H-H", [setsOf("Pendlay row", 3), restsOf(4), setsOf("Plank", 4), restsOf(4)]],
  ["R-R-R-R-H-H-H", [setsOf("Pendlay row", 4), restsOf(4), setsOf("Plank", 3), restsOf(4)]],
  ["R-H-H-H-H", [setsOf("Pendlay row", 1), restsOf(4), setsOf("Plank", 4), restsOf(4)]],
  ["R-R-R-H-H", [setsOf("Pendlay row", 3), setsOf("Plank", 2), restsOf(3)]],
])("by sets, a rest is taken after each set: %s", (order, lines) => {
  const steps = sessionRunSteps(plan(accessory(lines)), movements);

  const row = movement("Pendlay row").id;
  expect(steps.map((s) => (s.kind === "rest" ? "-" : s.movementId === row ? "R" : "H")).join("")).toBe(order);
});

it("each step has its planned time", () => {
  expect(sessionRunSteps(plan(superset(2)), movements).map((s) => s.cost)).toEqual([45, 30, 90, 45, 30]);
});

it("a Force part shares its cap between its sets and a text is one step", () => {
  const force = strength([set("Back squat", 5, 80), set("Back squat", 5, 80)], { capSeconds: 600 });
  const steps = sessionRunSteps(plan(force, freeForm("Mobilité")), movements);

  expect(steps.map((s) => [s.kind, s.cost])).toEqual([
    ["set", 300],
    ["set", 300],
    ["free", 0],
  ]);
});

it("the sets of a warm-up share its ten minutes", () => {
  const warmup = accessory(
    [line("Pendlay row", [12]), line("Plank", [null], [quantity("second", 60)]), line("Pendlay row", [12])],
    { isWarmup: true },
  );

  expect(sessionRunSteps(plan(warmup), movements).map((s) => s.cost)).toEqual([270, 60, 270]);
});

it("a WOD is one step, whatever its lines, planned for its duration, cap or intervals", () => {
  const lines = [line("Pull-up", [10]), line("Push-up", [15])];
  const steps = sessionRunSteps(
    plan(amrap(840, lines), forTime(720, lines), emom(60, 10, lines, { times: 2 })),
    movements,
  );

  expect(steps.map((s) => [s.kind, s.cost, s.movementId])).toEqual([
    ["wod", 840, null],
    ["wod", 720, null],
    ["wod", 1200, null],
  ]);
});

it("a rest stands between two parts on the screen only", () => {
  const made = plan(superset(), superset());
  const paced = sessionRunPaced(made, movements);

  expect(
    sessionRunPaced(made, movements, 300)
      .filter((s) => s.betweenParts)
      .map((s) => s.seconds),
  ).toEqual([300]);
  const rests = paced.filter((s) => s.betweenParts);
  expect(rests).toHaveLength(1);
  expect(rests[0]).toMatchObject({ kind: "rest", seconds: 120, cost: 120 });
  expect(paced.findIndex((s) => s.part === made.parts[1])).toBe(paced.findIndex((s) => s.betweenParts) + 1);
  expect(paced.filter((s) => !s.betweenParts)).toEqual(sessionRunSteps(made, movements));
});
