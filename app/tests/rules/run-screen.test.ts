import { expect, it } from "vitest";
import {
  type RunProgress,
  runChangeLoad,
  runChangeReps,
  runEndLift,
  runFail,
  runLower,
  runOpen,
  runPause,
  runRetry,
  runScale,
  runSkip,
  runStopSearch,
} from "../../src/rules/run-progress";
import { runPartTabs, runPlanned, runRounds, runStepView, runTimerText } from "../../src/rules/run-screen";
import type { SessionPart } from "../../src/rules/session";
import { accessory, amrap, forTime, freeForm, line, quantity, restLine, set, strength } from "../comparison/made-up";
import { runWords } from "./run-words";
import { attempts, Runner, runOf, search, superset } from "./runs";

// What assets/run.js writes on the screen of a step, after its browser tests.

const begin = (...parts: readonly SessionPart[]) => Runner.begin(runOf(parts));
const view = ({ plan, progress }: Runner) => runStepView(runWords, plan, progress);
const pause = (_: unknown, progress: RunProgress, now: number) => runPause(progress, now);

it("a set says its movement, its reps, its load and what comes next", () => {
  const run = begin(superset());
  expect(view(run)).toEqual({
    title: "2× Renfo A",
    phase: "À toi",
    name: "Pendlay row",
    target: "",
    variant: null,
    reps: { value: "12", unit: "reps", isChanged: false },
    load: { value: "50", unit: "kg", isChanged: false },
    barLoadKg: run.current.loadKg,
    isSided: false,
    easier: null,
    harder: null,
    hint: null,
    advice: null,
    reserves: null,
    canStopSearch: false,
    setUp: null,
    next: { name: "Plank", detail: "0:30" },
    main: { text: "Série terminée", isTimer: false },
    canFail: false,
    clock: null,
    controls: { isPaused: false, canUndo: false, canAddTime: false, canSkip: true },
  });
  run.do((plan, progress) => runChangeReps(plan, progress, 1));
  run.do((plan, progress) => runChangeLoad(plan, progress, 1));
  expect(view(run)).toMatchObject({ reps: { value: "13", isChanged: true }, load: { value: "52,5", isChanged: true } });
  expect(view(run.do(pause)).phase).toBe("En pause");
});

it("an effort is started, gets ready, runs and ends", () => {
  const run = begin(superset()).to(1);
  const time = () => runTimerText(run.plan, run.progress, run.now);
  // A loaded hold shows its longest.
  const carry = begin(accessory([line("Farmer carry", [null])]));
  expect(runTimerText(carry.plan, carry.progress, carry.now)).toBe("0:45");
  expect(view(run)).toMatchObject({ phase: "À toi", main: { text: "Lancer le chrono", isTimer: true }, reps: null });
  expect(time()).toBe("0:30");
  run.main();
  expect(view(run)).toMatchObject({ phase: "Prêt ?", main: { text: "Partir maintenant", isTimer: true } });
  expect(time()).toBe("3");
  run.wait(3);
  expect(view(run)).toMatchObject({ phase: "À toi", main: { text: "J’ai fini", isTimer: false } });
  run.wait(5);
  expect(time()).toBe("0:25");
});

it("a rest is told by its countdown, one without a length by its name", () => {
  const run = begin(superset()).to(2);
  expect(view(run)).toMatchObject({
    phase: "Récupère",
    name: null,
    target: "",
    reps: null,
    load: null,
    barLoadKg: null,
    next: { name: "Pendlay row", detail: "12 reps · 50 kg" },
    main: { text: "Passer le repos", isTimer: false },
    controls: { canUndo: true, canAddTime: true, canSkip: false },
  });
  expect(runTimerText(run.plan, run.progress, run.now)).toBe("1:30");

  const free = begin(accessory([line("Push-up", [12]), line("Rest", [null]), line("Plank", [null])]));
  expect(view(free).next).toEqual({ name: "Repos", detail: "" });
  free.main();
  expect(view(free)).toMatchObject({ name: "Repos", controls: { canAddTime: false } });
  expect(runTimerText(free.plan, free.progress, free.now)).toBeNull();
});

it("a rest that opens a part has nothing to undo, nor to skip", () => {
  const run = begin(accessory([restLine(60), line("Push-up", [12])]));
  expect(run.current.step.kind).toBe("rest");
  run.main();
  expect(run.current.name).toBe("Push-up");
  expect(view(run).controls).toMatchObject({ canUndo: false, canSkip: true });
});

it("the rest between two parts says the next one and its movements", () => {
  const run = begin(freeForm("Mobilité"), superset());
  expect(view(run)).toMatchObject({ target: "Mobilité", next: { name: "Repos", detail: "2:00" } });
  run.main();
  expect(view(run)).toMatchObject({
    setUp: { part: 1, title: "Puis 2× Renfo B", movements: ["Pendlay row", "Plank"] },
    next: null,
  });
});

it("the last set says the end of its part and what follows", () => {
  const run = begin(freeForm("Mobilité"), freeForm("Souplesse"));
  const { title } = view(run);
  run.do((plan, progress, now) => runOpen(plan, progress, 1, now));
  expect(view(run).next).toEqual({ name: `Fin : ${view(run).title}`, detail: "Puis le récapitulatif" });
  expect(title).not.toBe(view(run).title);
  run.do((plan, progress, now) => runOpen(plan, progress, 0, now));
  run.main();
  expect(view(run).setUp?.movements).toEqual([view(run).setUp?.title.replace("Puis ", "")]);
});

it("a WOD is launched, runs, is paused and said done, and leads to its score", () => {
  const run = begin(forTime(600, [line("Burpee", [50])]));
  expect(view(run)).toMatchObject({
    name: "For Time · cap 10 min",
    target: "Le plus vite possible",
    reps: null,
    load: null,
    next: { name: "Ton score", detail: "Puis le récapitulatif" },
    main: { text: "Lancer le chrono", isTimer: true },
    clock: null,
    controls: null,
  });
  run.main();
  expect(view(run)).toMatchObject({
    phase: "Prêt ?",
    target: "",
    main: { text: "Partir maintenant", isTimer: true },
    clock: { isPaused: false },
  });
  run.main();
  expect(view(run)).toMatchObject({ phase: "À toi", main: { text: "Terminé", isTimer: false } });
  expect(view(run.do(pause))).toMatchObject({ phase: "En pause", clock: { isPaused: true }, controls: null });
  const followed = begin(amrap(720, [line("Burpee", [10])]), freeForm("Mobilité"));
  expect(view(followed).next).toEqual({ name: "Repos", detail: "2:00" });
});

it("reps of each side are said with their load on one line", () => {
  const run = begin(accessory([line("DB Row", [10], [quantity("kg", 20)])]));
  expect(view(run)).toMatchObject({ isSided: true, target: "10 reps par bras · 20\u00a0kg" });
  expect(view(run).reps?.unit).toBe("reps par bras");
  // Only the barbell is drawn.
  expect(view(run)).toMatchObject({ load: { value: "20" }, barLoadKg: null });
  const walk = begin(accessory([line("Front rack lunge", [null], [quantity("m", 20)])]));
  expect(view(walk)).toMatchObject({ isSided: false, target: "20 m" });
  const pair = begin(accessory([line("DB Step-down", [8], [quantity("kg", 16, true)])]));
  expect(view(pair)).toMatchObject({ target: "8 reps par jambe · 2 ×\u00a016\u00a0kg", load: { unit: "kg × 2" } });
});

it("a variant says its place on the ladder, its box, and the way back", () => {
  const run = begin(accessory([line("Push-up", [12])]));
  const scale = (by: -1 | 1) => run.do((plan, progress) => runScale(plan, progress, by));
  expect(view(run)).toMatchObject({ variant: null, easier: "Knee push-up", target: "" });
  scale(1);
  scale(1);
  expect(view(run)).toMatchObject({
    name: "Box pike push-up",
    target: "60 cm",
    variant: { position: "Variante 4 sur 7", back: "Revenir à Push-up" },
    load: null,
  });
  for (let i = 0; i < 9; i++) scale(-1);
  expect(view(run)).toMatchObject({ name: "Knee push-up", easier: null, target: "" });
  for (let i = 0; i < 9; i++) scale(1);
  expect(view(run)).toMatchObject({ harder: null, variant: { position: "Variante 7 sur 7" } });
});

it("a variant has no load to correct, and says the reps of its side with its box", () => {
  const run = begin(accessory([line("Pull-up", [5], [quantity("kg", 5)])]));
  expect(view(run).load?.value).toBe("5");
  run.do((plan, progress) => runScale(plan, progress, -1));
  expect(view(run)).toMatchObject({ load: null, isSided: false });

  // No movement of the seed has both a ladder and sides yet.
  const push = runOf([accessory([line("Push-up", [12])])]);
  const sided = push.parts.map((part) => ({
    ...part,
    steps: part.steps.map((s) => ({ ...s, rungs: s.rungs?.map((r) => ({ ...r, side: "leg", isBox: true })) ?? null })),
  }));
  const box = Runner.begin({ ...push, parts: sided }).do((plan, progress) => runScale(plan, progress, 1));
  expect(view(box).target).toBe("12 reps par jambe · 60\u00a0cm");
});

it("words are said once, not again with what is planned", () => {
  expect(runPlanned(runWords, begin(freeForm("Mobilité")).current)).toBe("");
});

it("a failed attempt gets an advice, then only lighter loads once it was retried", () => {
  const run = begin(attempts()).to(6);
  expect(view(run)).toMatchObject({ canFail: true, hint: null });
  run.do(runFail);
  const failed = view(run);
  expect(failed).toMatchObject({ phase: "Échec", main: null, reps: null, load: null, next: null, canFail: false });
  expect(failed.advice).toMatchObject({
    title: "Échec à 105 kg",
    text: "Ça arrive. Récupère 3 min, puis retente la même charge une fois, ou baisse-la de 2,5 à 5 %.",
    retry: "Retenter 105 kg",
    stop: "Arrêter ce lift",
  });
  expect(failed.controls).toMatchObject({ canUndo: true, canSkip: false });
  const lower = failed.advice?.lower ?? [];
  expect(lower.map((l) => l.text)).toEqual(["Baisser à 102,5 kg (−2,5 %)", "Baisser à 100 kg (−5 %)"]);

  run.do(runRetry).to(8);
  expect(view(run).hint).toBe("Même charge, une seule fois de plus.");
  run.do(runFail);
  expect(view(run).advice).toMatchObject({ retry: null, title: "Échec à 105 kg" });
  expect(view(run).advice?.text).toMatch(/^Tu as déjà retenté/);
  run.do((plan, progress, now) => runLower(plan, progress, lower[0]?.loadKg ?? fail(), now)).to(10);
  expect(view(run)).toMatchObject({ hint: "Charge baissée après l’échec.", load: { value: "102,5" } });
  // The lift ends here: the attempt planned after it is not announced.
  expect(view(run).next?.name).toBe("Fin : Force A");
});

const fail = () => {
  throw new Error("There is no lighter load");
};

it("the search of a first max asks the reps left and says why each load", () => {
  const run = begin(search());
  expect(view(run)).toMatchObject({ hint: "Barre à vide, pour chauffer le mouvement.", canStopSearch: false });
  run.to(2);
  expect(view(run).hint).toMatch(/^Une charge légère pour commencer/);
  expect(view(run).canStopSearch).toBe(true);
  run.main();
  expect(view(run)).toMatchObject({ phase: "Série terminée", canStopSearch: false, hint: null, main: null });
  expect(view(run).reserves?.map((r) => [r.reserve, r.text, r.label])).toEqual([
    [0, "0", "0 rep en réserve"],
    [1, "1", "1 rep en réserve"],
    [2, "2", "2 reps en réserve"],
    [3, "3", "3 reps en réserve"],
    [4, "4", "4 reps en réserve"],
    [5, "5+", "5 reps ou plus en réserve"],
  ]);
  run.reserve(5);
  expect(view(run)).toMatchObject({ canStopSearch: true, hint: null });
  run.wait(120);
  expect(view(run)).toMatchObject({ canStopSearch: true, hint: "+5 kg d’après tes reps en réserve." });
});

it("the rest between two planned sets does not stop a search", () => {
  const run = begin(search()).to(1);
  expect(run.current.step.kind).toBe("rest");
  expect(view(run).canStopSearch).toBe(false);
});

it("a load the plan does not give is a dash, and a bar without a load is not drawn", () => {
  const run = begin(accessory([line("Front rack hold", [null])]));
  expect(view(run)).toMatchObject({ load: { value: "–", isChanged: false }, barLoadKg: null });
  run.do((plan, progress) => runChangeLoad(plan, progress, 1));
  expect(view(run)).toMatchObject({ load: { value: "20", isChanged: true } });
  expect(view(run).barLoadKg?.toString()).toBe("20");
  for (let i = 0; i < 9; i++) run.do((plan, progress) => runChangeLoad(plan, progress, -1));
  expect(view(run)).toMatchObject({ load: { value: "0" }, barLoadKg: null });
});

it("a step out of its part has no screen", () => {
  const run = begin(freeForm("Mobilité"));
  run.main();
  expect(() => view(run)).toThrow(RangeError);
});

it("the rounds of a part fill with its sets", () => {
  const run = begin(superset(3)).to(3).do(runSkip);
  const rounds = runRounds(runWords, run.plan, run.progress);
  expect(rounds?.label).toBe("Tour 2 sur 3");
  expect(rounds?.rounds.map((r) => [r.isCurrent, r.sets.map((s) => s.isDone)])).toEqual([
    [false, [true, true]],
    [true, [false, false]],
    [false, [false, false]],
  ]);
  const single = begin(freeForm("Mobilité"));
  expect(runRounds(runWords, single.plan, single.progress)).toBeNull();
});

it("the practice of a Renfo in transfer has the colour of its skill, one for no skill has none", () => {
  const part = accessory([line("Strict pull-up", [2]), restLine(120)], { times: 3 });
  const colours = (skills: readonly string[]) => {
    const { plan, progress } = Runner.begin(runOf([part], { skills }));
    return runRounds(runWords, plan, progress)?.rounds.flatMap((r) => r.sets.map((set) => set.skillset));
  };
  expect(colours(["strict-pull-up"])).toEqual(["pulling", "pulling", "pulling"]);
  expect(colours([])).toEqual([null, null, null]);
});

it("the row of parts says where each stands", () => {
  const part = () => accessory([line("Push-up", [12]), restLine(60)], { times: 2 });
  const warmup = accessory([line("Push-up", [12])], { isWarmup: true });
  const run = begin(warmup, part(), part(), part());
  const tabs = () => runPartTabs(runWords, run.plan, run.progress);
  expect(tabs().map((t) => [t.short, t.state, t.word])).toEqual([
    ["Éch.", "current", "en cours"],
    ["A", "next", "ensuite"],
    ["B", "todo", null],
    ["C", "todo", null],
  ]);
  run.do(runSkip);
  run.wait(120);
  run.do((plan, progress, now) => runOpen(plan, progress, 2, now)).to(1);
  run.do((plan, progress, now) => runOpen(plan, progress, 1, now));
  expect(tabs().map((t) => t.label)).toEqual([
    "Échauffement, Terminée · ajustée",
    "2× Renfo A, en cours, À faire",
    "2× Renfo B, ensuite, à finir",
    "2× Renfo C, À faire",
  ]);
  run.do((plan, progress, now) => runOpen(plan, progress, 3, now));
  expect(tabs().map((t) => [t.state, t.word, t.isDone, t.isChanged])).toEqual([
    ["done", null, true, true],
    ["todo", null, false, false],
    ["started", "à finir", false, false],
    ["current", "en cours", false, false],
  ]);
});

it("a part changed has a mark in place of its word", () => {
  const sets = strength([set("Deadlift", 5, 80), set("Deadlift", 5, 80)]);
  const run = begin(freeForm("Mobilité"), sets)
    .do((plan, progress, now) => runOpen(plan, progress, 1, now))
    .do(runFail);
  run.do((plan, progress, now) => runOpen(plan, progress, 0, now));
  const changed = runPartTabs(runWords, run.plan, run.progress)[1];
  expect(changed).toMatchObject({ state: "next", isDone: false, isChanged: true, word: null });
  const lift = begin(attempts()).to(4).do(runFail).do(runEndLift);
  const [tab] = runPartTabs(runWords, lift.plan, lift.progress);
  expect(tab).toMatchObject({ isDone: true, isChanged: true, word: null });
  const stopped = begin(search(), freeForm("Mobilité")).to(2).do(runStopSearch);
  expect(runPartTabs(runWords, stopped.plan, stopped.progress)[0]?.label).toBe("Force A, Terminée · ajustée");
});
