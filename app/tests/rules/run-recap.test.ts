import { expect, it } from "vitest";
import {
  runChangeLoad,
  runChangeReps,
  runEndLift,
  runFail,
  runLower,
  runOpen,
  runRetry,
  runScale,
  runScoreTime,
  runSkip,
  runStopSearch,
  runTypeScore,
} from "../../src/rules/run-progress";
import { runFailedSets, runFound, runRecap } from "../../src/rules/run-recap";
import type { SessionPart } from "../../src/rules/session";
import {
  accessory,
  emom,
  forTime,
  freeForm,
  line,
  movements,
  newId,
  quantity,
  restLine,
  set,
  strength,
} from "../comparison/made-up";
import { runWords } from "./run-words";
import { attempts, Runner, runOf, search } from "./runs";

// The summary of assets/run.js, after RunRecapTilesTests.cs and the other browser tests of a run.

const begin = (...parts: readonly SessionPart[]) => Runner.begin(runOf(parts));
const recap = ({ plan, progress }: Runner) => runRecap(runWords, plan, progress, movements, newId);

/** The tiles of a part: "Back squat | 3 × 3 · 80 kg | Ajusté, 1 passée". */
const tiles = (run: Runner, part = 0) =>
  recap(run)[part]?.tiles.map(({ name, scheme, tags }) =>
    [name, scheme.join(" / ").replaceAll("\u00a0", " "), tags.map((t) => t.text).join(", ")].join(" | "),
  );

const more = (plan: Runner["plan"], progress: Runner["progress"]) => runChangeReps(plan, progress, 1);
const less = (plan: Runner["plan"], progress: Runner["progress"]) => runChangeReps(plan, progress, -1);
const heavier = (plan: Runner["plan"], progress: Runner["progress"]) => runChangeLoad(plan, progress, 1);

it("the sets of a movement are told together, the corrected and the skipped ones tagged", () => {
  const run = begin(accessory([line("Pendlay row", [12], [quantity("kg", 20)]), restLine(60)], { times: 3 }));
  run.do(more).to(2).to(4).do(runSkip);
  expect(run.progress.screen).toBe("end");
  expect(recap(run)[0]?.tiles[0]?.scheme).toEqual(["13-12 · 20\u00a0kg"]);
  expect(tiles(run)).toEqual(["Pendlay row | 13-12 · 20 kg | Ajusté, 1 passée"]);
});

it("the warm-up of a lift is apart, one set of 5 being 5 × 50 kg", () => {
  const work = set("Back squat", 3, 80);
  const run = begin(strength([set("Back squat", 5, 50, { isWarmup: true }), work, work, work])).toTheEnd();
  expect(tiles(run)).toEqual(["Back squat | 5 × 50 kg | Éch.", "Back squat | 3 × 3 · 80 kg | "]);
});

it("reps that differ are listed up to 6 sets, then as a range; loads are a range", () => {
  const sets = (count: number) => begin(accessory([line("Pendlay row", [12], [quantity("kg", 20)])], { times: count }));
  const six = sets(6);
  six.main();
  expect(tiles(six.do(less).do(heavier).toTheEnd())).toEqual([
    "Pendlay row | 12-11-12-12-12-12 · 20 à 22,5 kg | Ajusté",
  ]);
  const seven = sets(7);
  seven.main();
  expect(tiles(seven.do(less).toTheEnd())).toEqual(["Pendlay row | 7 × 11 à 12 · 20 kg | Ajusté"]);
  // As numbers: 9 comes before 10.
  const wide = begin(accessory([line("Push-up", [10])], { times: 7 }))
    .do(less)
    .toTheEnd();
  expect(tiles(wide)).toEqual(["Push-up | 7 × 9 à 10 | Ajusté"]);
});

it("a run stopped on the way says the sets not done", () => {
  const run = begin(accessory([line("Push-up", [12]), line("Plank", [null], [quantity("second", 45)])], { times: 2 }));
  run.main();
  expect(tiles(run)).toEqual(["Push-up | 12 | 1 non faite", "Plank | – | 2 non faites"]);
});

it("holds, distances and words are told by their length, their quantity, or as done", () => {
  const lines = [line("Plank", [null], [quantity("second", 45)]), line("Row erg", [null], [quantity("m", 500)])];
  const run = begin(accessory(lines, { times: 2 }), freeForm("Mobilité")).toTheEnd();
  expect(tiles(run)).toEqual(["Plank | 2 × 45 s | ", "Row erg | 2 × 500 m | "]);
  expect(recap(run)[0]?.tiles[0]?.scheme).toEqual(["2 × 45\u00a0s"]);
  expect(recap(run)[1]?.tiles).toMatchObject([{ scheme: ["faite"], tags: [] }]);
});

it("reps to do in a time have both, with their load", () => {
  const timed = line("Pendlay row", [5], [quantity("kg", 50), quantity("second", 30)]);
  expect(tiles(begin(accessory([timed])).toTheEnd())).toEqual(["Pendlay row | 5 · 30 s · 50 kg | "]);
});

it("a loaded hold is told by how long it was held, and by its load", () => {
  const run = begin(accessory([line("Farmer carry", [null], [quantity("kg", 24, true)])], { times: 2 }));
  for (const held of [40, 25]) {
    run.main();
    run.wait(3);
    run.wait(held);
    run.main();
  }
  expect(tiles(run)).toEqual(["Farmer carry | 2 × 25 s à 40 s · 2 × 24 kg | "]);
});

it("reps of each side have their side and their load on lines of their own", () => {
  const run = begin(accessory([line("DB Row", [10], [quantity("kg", 20)])], { times: 3 })).toTheEnd();
  expect(recap(run)[0]?.tiles[0]?.scheme).toEqual(["3 × 10", "par bras", "20\u00a0kg"]);
  const leg = begin(accessory([line("DB Step-down", [8])])).toTheEnd();
  expect(recap(leg)[0]?.tiles[0]?.scheme).toEqual(["8", "par jambe"]);
});

it("a variant has its own tile, with its box and the movement it replaces", () => {
  const harder = (plan: Runner["plan"], progress: Runner["progress"]) => runScale(plan, progress, 1);
  const run = begin(accessory([line("Push-up", [12])], { times: 2 }))
    .do(harder)
    .do(harder)
    .toTheEnd();
  expect(tiles(run)).toEqual(["Box pike push-up | 12 · 60 cm | ", "Push-up | 12 | "]);
  expect(recap(run)[0]?.tiles.map((t) => t.instead)).toEqual(["au lieu de Push-up", null]);
});

it("a variant of a set with a load has none, whatever load was tried before", () => {
  const run = begin(accessory([line("Pull-up", [5], [quantity("kg", 5)])])).do(heavier);
  run.do((plan, progress) => runScale(plan, progress, -1)).toTheEnd();
  expect(tiles(run)?.map((tile) => tile.split(" | ").slice(1))).toEqual([["5 · 60 cm", ""]]);
});

it("a failed set of an ordinary Force part is told alone", () => {
  const sets = [1, 2, 3].map(() => set("Deadlift", 5, 80));
  const run = begin(strength(sets));
  run.main();
  run.do(runFail).toTheEnd();
  expect(tiles(run)).toEqual(["Deadlift | 5 × 80 kg | ", "Deadlift | 5 × 80 kg | Échec", "Deadlift | 5 × 80 kg | "]);
});

it("the attempts lifted are told one by one, and a failed one is listed once it is left", () => {
  expect(tiles(begin(attempts()).toTheEnd())?.slice(1)).toEqual([
    "Back squat | 1 × 100 kg | ",
    "Back squat | 1 × 105 kg | ",
    "Back squat | 1 × 107,5 kg | ",
  ]);
  const asked = begin(attempts()).to(4).do(runFail);
  expect(runFailedSets(runWords, asked.plan, asked.progress)).toEqual([]);
});

it("each attempt of a PR session is told alone, the failed ones tagged", () => {
  const run = begin(attempts()).to(6).do(runFail).do(runRetry).to(8).do(runFail);
  const lower = (plan: Runner["plan"], progress: Runner["progress"], now: number) =>
    runLower(plan, progress, set("Back squat", 1, "102.5").loadKg, now);
  run.do(lower).toTheEnd();
  expect(tiles(run)).toEqual([
    "Back squat | 5-3 · 50 à 70 kg | Éch.",
    "Back squat | 1 × 100 kg | ",
    "Back squat | 1 × 105 kg | Échec",
    "Back squat | 1 × 105 kg | Échec",
    "Back squat | 1 × 102,5 kg | ",
  ]);
  expect(runFailedSets(runWords, run.plan, run.progress)).toEqual([
    "Force A · Back squat : 1 reps · 105 kg",
    "Force A · Back squat : 1 reps · 105 kg",
  ]);
});

it("the attempts after a lift ended early are neither done nor missing", () => {
  const run = begin(attempts()).to(4).do(runFail).do(runEndLift);
  expect(tiles(run)?.slice(1)).toEqual(["Back squat | 1 × 100 kg | Échec"]);
});

it("a search says what it found, its heaviest full set of 3", () => {
  const run = begin(search()).to(2).reserve(5);
  run.wait(120);
  run.reserve(3);
  run.do(runStopSearch);
  const found = () => runFound(runWords, run.plan, run.progress).map((f) => f.text);
  expect(found()).toEqual(["Bench press · Ton premier 3RM : 30 kg"]);
  expect(tiles(run)).toEqual([
    "Bench press | 10 × 20 kg | Éch.",
    "Bench press | 3 × 25 kg | 5+ en réserve",
    "Bench press | 3 × 30 kg | 3 en réserve",
  ]);
  // Opened again, its last set of 3 failed after all.
  run.do((plan, progress, now) => runOpen(plan, progress, 0, now)).do(runFail);
  expect(found()).toEqual(["Bench press · Ton premier 3RM : 25 kg"]);
});

it("the warm-up sets of a search are told together", () => {
  const warm = { isWarmup: true };
  const sets = [set("Bench press", 10, 20, warm), set("Bench press", 10, 20, warm), set("Bench press", 3, 25)];
  const run = begin(strength(sets, { firstPrSearch: true })).to(4);
  expect(tiles(run)?.[0]).toBe("Bench press | 2 × 10 · 20 kg | Éch.");
});

it("a set of a search that is not a full 3 finds nothing", () => {
  const none = ["Bench press · Aucune série de 3 complète : pas encore de PR."];
  const found = (run: Runner) => runFound(runWords, run.plan, run.progress);
  expect(found(begin(search()).to(2)).map((f) => f.text)).toEqual(none);
  expect(found(begin(search()).to(2).do(runFail)).map((f) => f.text)).toEqual(none);
  expect(found(begin(search()).to(2).do(runSkip)).map((f) => f.text)).toEqual(none);
  expect(found(begin(search()).to(2).do(less).reserve(0))).toEqual([{ loadKg: null, text: none[0] }]);
  expect(found(begin(attempts()))).toEqual([]);
});

it("a WOD has its score once it is valid, one skipped or not reached says it on its tiles", () => {
  const wod = () => forTime(600, [line("Thruster", [21], [quantity("kg", 43)]), restLine(60), line("Burpee", [10])]);
  const run = begin(wod());
  expect(recap(run)[0]).toMatchObject({ title: "For Time A", score: null });
  expect(recap(run)[0]?.tiles.map((t) => [t.name, t.tags.map((g) => g.text)])).toEqual([
    ["Thruster", ["1 non faite"]],
    ["Burpee", ["1 non faite"]],
  ]);
  run.toTheEnd();
  expect(recap(run)[0]?.score).toBeNull();
  run.do((_, progress) => runTypeScore(progress, 0, runScoreTime("8:20")));
  expect(recap(run)[0]?.score).toMatch(/8:20/);
  expect(recap(run)[0]?.tiles[0]?.tags).toEqual([]);

  // The result of an EMOM is there from the start: it is said only of one that was done.
  const every = () => emom(60, 10, [line("Burpee", [5])]);
  expect(recap(begin(every()))[0]?.score).toBeNull();
  expect(recap(begin(every()).do(runSkip))[0]?.score).toBeNull();
  expect(recap(begin(every()).toTheEnd())[0]?.score).not.toBeNull();

  const skipped = begin(wod()).do(runSkip);
  expect(recap(skipped)[0]?.score).toBeNull();
  expect(recap(skipped)[0]?.tiles[0]?.tags).toEqual([{ kind: "skipped", text: "1 passée" }]);
});
