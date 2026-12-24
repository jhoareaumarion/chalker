import { expect, it } from "vitest";
import { Decimal } from "../../src/rules/decimal";
import { runAdjust, runBarbellLoads, runBlocks, runPlates } from "../../src/rules/run-model";
import {
  runChange,
  runGears,
  runLength,
  runLoading,
  runNumber,
  runPartName,
  runRungs,
  runScoreTitle,
  runStepLine,
  runStepSkillset,
  runWodLines,
  runWodName,
  runWodTarget,
  runWodTiles,
} from "../../src/rules/run-text";
import type { SessionPart } from "../../src/rules/session";
import { sessionEquipmentOf } from "../../src/rules/session-equipment";
import { sessionRunSteps } from "../../src/rules/session-run-steps";
import {
  accessory,
  amrap,
  emom,
  forTime,
  freeForm,
  line,
  movementCatalogue,
  movements,
  newId,
  quantity,
  restLine,
  session,
  set,
  strength,
} from "../comparison/made-up";
import { runWords } from "./run-words";

// The texts that Run.cshtml writes itself: no C# class to compare them with.

const plan = (...parts: readonly SessionPart[]) => session("2026-12-05", parts, { isPlanned: true });
const kg = (...values: readonly (number | string)[]) => values.map((v) => Decimal.of(v));

it("numbers and lengths are written as a run says them", () => {
  expect(kg(80, "82.5", "1.25", "0.5").map(runNumber)).toEqual(["80", "82,5", "1,25", "0,5"]);
  expect([0, 59, 60, 90, 840].map((s) => runLength(runWords, s))).toEqual([
    "0 s",
    "59 s",
    "1 min",
    "1 min 30 s",
    "14 min",
  ]);
});

it("a part goes by its type and letter, a warm-up and an active recovery by their names", () => {
  const words = freeForm("Vélo");
  expect(runPartName(runWords, { part: words, letter: "B" }, null)).toBe("Libre B");
  expect(runPartName(runWords, { part: words, letter: "A" }, "recover")).toBe("Récup active · 20\u00a0min");
  expect(runPartName(runWords, { part: words, letter: "A" }, "lighten")).toBe("Libre A");
  expect(runPartName(runWords, { part: accessory([]), letter: null }, null)).toBe("Échauffement");
  expect(runPartName(runWords, { part: accessory([]), letter: "A" }, "recover")).toBe("Renfo A");
});

const burpees = () => [line("Burpee", [10])];

it("a WOD goes by its type and length", () => {
  const named = (part: Parameters<typeof runWodName>[1]) => [
    runWodName(runWords, part),
    runWodTarget(runWords, part),
    runScoreTitle(runWords, part, "A"),
    runWodLines(runWords, part),
  ];
  expect(named(amrap(840, burpees()))).toEqual([
    "AMRAP 14 min",
    "Le plus de tours possible",
    "AMRAP A · 14 min",
    "Un tour",
  ]);
  expect(named(amrap(90, [line("Burpee", [null])]))).toEqual([
    "AMRAP 1 min 30 s",
    "Max de reps dans le temps",
    "AMRAP A · 1 min 30 s",
    "Le WOD",
  ]);
  expect(named(forTime(720, burpees()))).toEqual([
    "For Time · cap 12 min",
    "Le plus vite possible",
    "For Time A · cap 12 min",
    "Le WOD",
  ]);
  expect(named(forTime(null, burpees()))).toEqual(["For Time", "Le plus vite possible", "For Time A · ", "Le WOD"]);
  expect(named(emom(60, 10, burpees()))).toEqual([
    "EMOM 10 × 1 min",
    "Chaque minute",
    "EMOM A · 10 × 1 min",
    "Chaque intervalle",
  ]);
  expect(named(emom(90, 5, burpees()))[1]).toBe("Toutes les 1 min 30 s");
});

it("an EMOM whose movements take turns goes by its whole length", () => {
  const turn = { intervalSeconds: 60 };
  const part = emom(60, 10, [line("Burpee", [10], [], turn), line("Wall ball", [15], [], turn)]);
  expect(runWodName(runWords, part)).toBe("EMOM 10 min");
  expect(runWodTarget(runWords, part)).toBe("Chaque mouvement à son tour, en boucle");
  expect(runScoreTitle(runWords, part, "A")).toBe("EMOM A · 10 min");
  expect(runWodLines(runWords, part)).toBe("Un passage");
});

it("a WOD done several times says it, a benchmark goes by its name", () => {
  expect(runWodName(runWords, amrap(300, burpees(), { times: 3 }))).toMatch(/3.*AMRAP 5 min$/);
  const fran = forTime(600, [line("Thruster", [21])], { benchmarkKey: "fran", benchmarkVersion: "rx" });
  expect(runWodName(runWords, fran)).toBe("Fran · Rx");
  expect(runScoreTitle(runWords, fran, "A")).toBe("Fran · Rx");
});

it("a buy-in or blocks head the lines of a WOD themselves", () => {
  const buyIn = line("Row erg", [null], [quantity("cal", 15)], { isBuyIn: true });
  expect(runWodLines(runWords, amrap(840, [buyIn, line("Burpee", [10])]))).toBeNull();
});

it("the movements of a WOD have their round and their quantity, its rests none", () => {
  const part = forTime(600, [
    line("Thruster", [21], [quantity("kg", 43)]),
    restLine(60),
    line("Row erg", [null], [quantity("m", 500)]),
  ]);
  const tiles = runWodTiles(runWords, part, movements);
  expect(tiles.map((t) => t.name)).toEqual(["Thruster", "Row erg"]);
  expect(tiles[0]?.scheme).toMatch(/21.*43/);
  expect(tiles[1]?.scheme).toMatch(/500/);
});

it("what an adjustment changed is said from the old to the new", () => {
  const planned = plan(
    strength([set("Back squat", 5, 100)]),
    amrap(840, burpees()),
    emom(60, 10, burpees()),
    forTime(720, burpees()),
    forTime(720, burpees(), { times: 5 }),
  );
  const { changes, replaced } = runAdjust(planned, "lighten", movements, runWords, newId);
  const said = changes.map((change) => {
    const { name, from, to } = runChange(runWords, change, movements);
    return `${name ?? ""}: ${from} → ${to}`;
  });
  expect(said).toContain("Back squat: 100 → 75 kg");
  expect(said).toContain(": 14 min → 10 min");
  expect(said).toContain(": 10 intervalles → 7");
  expect(said).toContain("Burpee: 10 → 7");
  expect(said).toContain("Cap: 12 min → 9 min");
  expect(said).toContain(": 5 rounds → 3");
  expect(replaced).toEqual([]);
});

it("a step of the list says its movement, reps, load and time", () => {
  const said = (...parts: readonly SessionPart[]) =>
    sessionRunSteps(plan(...parts), movements).map((step) => runStepLine(runWords, step));
  const lines = [
    line("DB Row", [10], [quantity("kg", "22.5", true)]),
    restLine(90),
    line("Plank", [null], [quantity("second", 45)]),
    line("Box jump", [8], [quantity("cm", 60)]),
    line("Rest", [null]),
    line("Push-up", [12]),
  ];
  expect(said(accessory(lines), freeForm("Mobilité"), amrap(840, burpees()))).toEqual([
    "DB Row · 10 reps par bras · 2 × 22,5 kg",
    "Repos 1:30",
    "Plank · 0:45",
    "Box jump · 8 reps · 60 cm",
    "Repos",
    "Push-up · 12 reps",
    "Mobilité",
    "AMRAP 14 min",
  ]);
});

it("a step has the colour of its skillset, not in a warm-up", () => {
  const skillsets = { "push-up": "push" };
  const [step] = sessionRunSteps(plan(accessory([line("Push-up", [12])])), movements);
  const [warmup] = sessionRunSteps(plan(accessory([line("Push-up", [12])], { isWarmup: true })), movements);
  const [other] = sessionRunSteps(plan(accessory([line("Plank", [null])])), movements);
  const [text] = sessionRunSteps(plan(freeForm("Mobilité")), movements);
  if (!step || !warmup || !other || !text) throw new Error("A plan has no step");
  expect([step, warmup, other, text].map((s) => runStepSkillset(s, skillsets))).toEqual(["push", null, null, null]);
  // A name that every object has is no movement.
  expect(runStepSkillset({ ...step, movement: "constructor" }, skillsets)).toBeNull();
});

it("a ladder says its boxes, the easiest rung first", () => {
  const [step, hold] = sessionRunSteps(plan(accessory([line("Push-up", [12]), line("Plank", [null])])), movements);
  if (!step || !hold) throw new Error("The plan has no step");
  const rungs = runRungs(runWords, step);
  expect(rungs?.[0]).toEqual({ name: "Knee push-up", side: null, isBox: false });
  expect(rungs?.filter((r) => r.isBox).map((r) => r.name)).toContain("Box pike push-up");
  expect(runRungs(runWords, { ...step, loadable: step.loadable, movement: null })).toBeNull();
});

it("a load says its plates of one side, or why it cannot be made", () => {
  const bar = Decimal.of(20);
  const plates = kg(20, 10, "2.5");
  const said = (load: number | string) => runLoading(runWords, Decimal.of(load), bar, plates);
  expect(said("17.5")).toBe("Moins que la barre");
  expect(said(20)).toBe("Barre seule");
  expect(said(65)).toBe("20 + 2,5 par côté");
  expect(said("21.3")).toBe("Impossible à charger exactement");
});

const gears = (parts: readonly SessionPart[], barKg = 20) => {
  const blocks = runBlocks(plan(...parts), movements, 120, movementCatalogue);
  const [block] = blocks;
  if (!block) throw new Error("The plan has no part");
  const plates = runPlates(blocks, barKg, movements, movementCatalogue);
  return runGears(runWords, block.equipment, block.steps, Decimal.of(barKg), plates, movements);
};

it("a session takes out its bar, the plates of both sides, and the rest", () => {
  const { bar, others } = gears([strength([set("Back squat", 5, 100), set("Back squat", 5, 125)])]);
  expect(others).toEqual([]);
  expect(bar?.name).toBe("1 × Barre 20 kg");
  expect(bar?.plates.map((p) => [p.name, p.note])).toEqual([
    ["4 × 20 kg", "2 par côté"],
    ["2 × 10 kg", "1 par côté"],
    ["2 × 2,5 kg", "1 par côté"],
  ]);
  expect(bar).toMatchObject({ alone: null, unmade: [] });
});

it("a bar alone says so, and a load that no plates give says why", () => {
  expect(gears([strength([set("Bench press", 10, 20)])]).bar).toMatchObject({
    plates: [],
    alone: "Barre seule",
    unmade: [],
  });
  // Without a load in the plan, nothing says that the bar is alone.
  expect(gears([accessory([line("Back squat", [10])])]).bar).toMatchObject({ plates: [], alone: null });
  const { bar } = gears([strength([set("Bench press", 10, 15), set("Bench press", 5, "41.3")])]);
  expect(bar?.alone).toBeNull();
  expect(bar?.unmade).toEqual(["Moins que la barre : 15 kg", "Impossible à charger exactement : 41,3 kg"]);
});

it("the other implements go by their number and load, or by their name", () => {
  const { bar, others } = gears([
    accessory([line("KB Row", [10], [quantity("kg", 24)]), line("Pull-up", [5]), line("Plank", [null])]),
  ]);
  expect(bar).toBeNull();
  expect(others).toEqual([
    { implement: "kettlebell", name: "1 × 24 kg", note: "KB" },
    { implement: "pull-up-bar", name: "Barre de traction", note: null },
  ]);
  expect(sessionEquipmentOf(freeForm("x"), movements, movementCatalogue, [])).toEqual([]);
});

it("a set without weight puts nothing on the bar", () => {
  const [step] = sessionRunSteps(plan(strength([set("Bench press", 5, 40)])), movements);
  if (!step) throw new Error("The plan has no step");
  const loads = runBarbellLoads([step, { ...step, loadKg: Decimal.of(0) }, step], movements, movementCatalogue);
  expect(loads.map(String)).toEqual(["40"]);
});
