import { expect, it } from "vitest";
import { runBlocks } from "../../src/rules/run-model";
import { runProgressKey } from "../../src/rules/run-plan";
import type { SessionPart } from "../../src/rules/session";
import {
  accessory,
  amrap,
  CREATED,
  freeForm,
  line,
  movement,
  movementCatalogue,
  movements,
  quantity,
  restLine,
  session,
  set,
  strength,
} from "../comparison/made-up";
import { attempts, runOf, search, superset } from "./runs";

// The `data-` attributes of Run.cshtml.

it("each part has its title, its letter and its steps", () => {
  const warmup = accessory([line("Push-up", [12])], { isWarmup: true });
  const plan = runOf([warmup, superset(), freeForm("Mobilité"), search()]);
  expect(plan.parts.map((p) => [p.short, p.title, p.steps.length, p.searches])).toEqual([
    ["Éch.", "Échauffement", 2, false],
    ["A", "2× Renfo A", 6, false],
    ["B", "Libre B", 2, false],
    ["C", "Force C", 3, true],
  ]);
  expect(plan.restName).toBe("Repos");
});

it("a set is said by its movement, its load and its ladder", () => {
  const [part] = runOf([superset()]).parts;
  expect(part?.steps[0]).toMatchObject({
    kind: "set",
    name: "Pendlay row",
    detail: "",
    reps: 12,
    loadable: true,
    pair: false,
    usesBar: true,
    isForce: false,
    isAttempt: false,
    searchAdds: null,
    cost: 45,
    round: 1,
    rounds: 2,
    rungs: null,
    rung: null,
    added: null,
  });
  expect(part?.steps[1]).toMatchObject({ kind: "timed", seconds: 30, usesBar: false });
  expect(part?.steps[2]).toMatchObject({ kind: "rest", name: "Repos", seconds: 90 });

  const [scaled] = runOf([accessory([line("Push-up", [12]), line("Box jump", [8], [quantity("cm", 60)])])]).parts;
  expect(scaled?.steps[0]).toMatchObject({ name: "Push-up", rung: 1, rounds: null });
  expect(scaled?.steps[0]?.rungs?.[1]?.name).toBe("Push-up");
  expect(scaled?.steps[1]?.detail).toBe("60 cm");
});

it("the attempts of a PR session are its work sets, an ordinary Force part has none", () => {
  const sets = (part: SessionPart) =>
    runOf([part]).parts[0]?.steps.flatMap((s) => (s.kind === "set" ? [[s.isForce, s.isWarmup, s.isAttempt]] : []));
  expect(sets(attempts())).toEqual([
    [true, true, false],
    [true, true, false],
    [true, false, true],
    [true, false, true],
    [true, false, true],
  ]);
  expect(sets(strength([set("Deadlift", 5, 80), set("Deadlift", 5, 80)]))).toEqual([
    [true, false, false],
    [true, false, false],
  ]);
});

it("only the sets of 3 of a search say what to add", () => {
  const steps = runOf([search()]).parts[0]?.steps ?? [];
  expect(steps.map((s) => s.searchAdds?.map(String) ?? null)).toEqual([
    null,
    null,
    ["0", "0", "2.5", "2.5", "2.5", "5"],
  ]);
});

it("a WOD is one step with what its score asks", () => {
  const [, part] = runOf([freeForm("Mobilité"), amrap(720, [line("Burpee", [10])])]).parts;
  expect(part?.steps).toMatchObject([{ kind: "wod", name: "AMRAP 12 min", detail: "Le plus de tours possible" }]);
  expect(part?.wod).toMatchObject({ index: 1, scoreTitle: "AMRAP B · 12 min", movements: [{ name: "Burpee" }] });
  expect(runOf([freeForm("Mobilité")]).parts[0]?.wod).toBeNull();
});

it("words are one step with their text, and an active recovery has its name", () => {
  expect(runOf([freeForm("Mobilité")]).parts[0]?.steps).toMatchObject([
    { kind: "free", name: "Libre A", detail: "Mobilité" },
  ]);
  const [recovery] = runOf([freeForm("Vélo, facile")], { adjustment: "recover" }).parts;
  expect(recovery).toMatchObject({
    title: "Récup active · 20\u00a0min",
    steps: [{ name: "Récup active · 20\u00a0min" }],
  });
});

it("the progress is kept for one plan, its rests and its adjustment", () => {
  const key = (parts: readonly SessionPart[], adjustment: Parameters<typeof runProgressKey>[2] = null) => {
    const plan = session("2026-12-05", parts, {
      id: "plan",
      isPlanned: true,
      plannedLifts: [movement("Back squat").id],
    });
    return runProgressKey(plan, runBlocks(plan, movements, 120, movementCatalogue), adjustment);
  };
  expect(key([freeForm("Mobilité")])).toBe(`plan:${CREATED}`);
  expect(key([freeForm("Mobilité")], "lightenWod")).toBe(`plan:${CREATED}:wod`);
  expect(key([attempts()])).toBe(`plan:${CREATED}:4`);
  expect(key([attempts()], "lighten")).toBe(`plan:${CREATED}:4:lighten`);
  expect(key([accessory([line("Push-up", [12]), restLine(60)], { times: 3 })])).toBe(`plan:${CREATED}`);
});
