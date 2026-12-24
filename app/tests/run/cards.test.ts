import { expect, it } from "vitest";
import { runFail, runHome, runPause, runReserve } from "../../src/rules/run-progress";
import type { SessionPart } from "../../src/rules/session";
import { cardKey, runCards } from "../../src/run/cards";
import {
  accessory,
  amrap,
  emom,
  forTime,
  freeForm,
  line,
  quantity,
  restLine,
  set,
  strength,
} from "../comparison/made-up";
import { attempts, Runner, runOf, search, superset } from "../rules/runs";

const begin = (...parts: SessionPart[]) => Runner.begin(runOf(parts));
const plain = (text: string) => text.replaceAll(/[\u00a0\u202f]/g, " ").replaceAll("’", "'");
const pause = (run: Runner) => run.do((_, progress, now) => runPause(progress, now));

/** The cards in words, with the seconds from now: title, text, time or chip, bar, buttons. */
function cardsOf({ plan, progress, now }: Runner) {
  const from = (at: number) => (at - now) / 1000;
  return runCards(plan, progress, now).cards.map(({ at, title, text, chip, clock, bar, buttons }) => [
    from(at),
    plain(title),
    plain(text),
    clock ? `${clock.counts} ${from(clock.from)} ${from(clock.to)}` : chip,
    bar && `${bar.done / 1000}/${bar.total / 1000}${bar.moves ? " moves" : ""}`,
    buttons.map((button) => plain(button.text)).join(", "),
  ]);
}
const ringsOf = ({ plan, progress, now }: Runner) =>
  runCards(plan, progress, now).rings.map(({ at, alert }) => [
    (at - now) / 1000,
    alert && plain(`${alert.title} / ${alert.text}`),
  ]);

const wallBall = () => amrap(840, [line("Wall ball", [15], [quantity("kg", 9)]), line("Burpee", [10])]);

it("a set waits, a rest counts down, and its end calls the athlete back", () => {
  const run = begin(accessory([line("Back squat", [5], [quantity("kg", 85)]), restLine(180)], { times: 2 }));
  expect(cardsOf(run)).toEqual([
    [0, "Back squat · série 1 sur 2", "5 reps · 85 kg · ensuite repos 3:00", "À toi", null, "Série terminée"],
  ]);
  expect(ringsOf(run)).toEqual([]);
  run.main();
  run.wait(48);
  expect(cardsOf(run)).toEqual([
    [
      0,
      "Repos, puis série 2 sur 2",
      "Back squat · 5 reps · 85 kg",
      "down -48 132",
      "48/180 moves",
      "Pause, + 15 s, Passer",
    ],
    [132, "Back squat · série 2 sur 2", "5 reps · 85 kg", "À toi", null, "Série terminée"],
  ]);
  expect(ringsOf(run)).toEqual([[132, "Repos terminé / À toi : Back squat · 5 reps · 85 kg"]]);
  pause(run);
  expect(cardsOf(run)).toEqual([
    [0, "En pause · reste 2:12", "Repos, puis série 2 sur 2", "Pause", "48/180", "Reprendre, Passer"],
  ]);
  expect(ringsOf(run)).toEqual([]);
});

it("a hold has its countdown, its time, then its rest", () => {
  const run = begin(superset(2));
  run.main();
  run.main();
  expect(cardsOf(run)).toEqual([
    [0, "Prêt ? Plank", "0:30 · série 1 sur 2", "down 0 3", "0/3 moves", "Pause, Partir maintenant"],
    [3, "Plank · série 1 sur 2", "0:30 · ensuite repos 1:30", "down 3 33", "0/30 moves", "Pause, J'ai fini"],
    [
      33,
      "Repos, puis série 2 sur 2",
      "Pendlay row · 12 reps · 50 kg",
      "down 33 123",
      "0/90 moves",
      "Pause, + 15 s, Passer",
    ],
    [123, "Pendlay row · série 2 sur 2", "12 reps · 50 kg · ensuite Plank", "À toi", null, "Série terminée"],
  ]);
  expect(ringsOf(run)).toEqual([
    [3, null],
    [33, "Plank : temps écoulé / Repos de 1:30 en cours"],
    [123, "Repos terminé / À toi : Pendlay row · 12 reps · 50 kg"],
  ]);
});

it("a loaded hold may last longer than planned, and beeps when it has lasted that", () => {
  const run = begin(accessory([line("Farmer carry", [null, null], [quantity("kg", 40)])]));
  run.main();
  run.wait(3);
  expect(cardsOf(run)[0]).toEqual([
    0,
    "Farmer carry · série 1 sur 2",
    "40 kg · 0:30 à 0:45",
    "down 0 45",
    "0/45 moves",
    "Pause, J'ai fini",
  ]);
  expect(ringsOf(run)[0]).toEqual([30, null]);
  // Past it, it does not beep again.
  run.wait(31);
  expect(ringsOf(run)).toHaveLength(1);
});

it("an AMRAP is announced by its movements, and its end asks for the score", () => {
  const run = begin(strength([set("Back squat", 5, 85)]), wallBall());
  run.main();
  expect(cardsOf(run)).toEqual([
    [0, "Repos, puis AMRAP B", "Wall ball, Burpee", "down 0 120", "0/120 moves", "Pause, + 15 s, Passer"],
    [120, "AMRAP B · 14 min", "Wall ball, Burpee", "À toi", null, "Lancer le chrono"],
  ]);
  expect(ringsOf(run)).toEqual([[120, "Repos terminé / À toi : AMRAP B"]]);
  run.wait(120);
  run.main();
  run.wait(3);
  run.wait(288);
  expect(cardsOf(run)).toEqual([
    [0, "AMRAP B · 14 min", "Wall ball, Burpee", "down -288 552", "288/840 moves", "Pause"],
    [552, "Séance à valider", "16 min · pas encore enregistrée", null, null, ""],
  ]);
  expect(ringsOf(run)).toEqual([[552, "AMRAP terminé / Note ton score dans Chalker"]]);
  expect(runCards(run.plan, run.progress, run.now).cards.map(({ isOngoing }) => isOngoing)).toEqual([true, false]);
  // Back on « Ta séance » with nothing left to do in its part.
  run.wait(552);
  run.do((_, progress, now) => runHome(progress, now));
  expect(cardsOf(run)).toEqual([[0, "AMRAP B", "Pas encore enregistrée", null, null, ""]]);
});

it("an EMOM has a card and a beep for each interval, with what it asks", () => {
  const swing = line("Russian kettlebell swing", [12], [quantity("kg", 24)]);
  const run = begin(emom(60, 3, [swing, line("Burpee", [5])]));
  run.main();
  run.wait(3);
  run.wait(70);
  const asks = "12 Russian kettlebell swing, 5 Burpee";
  expect(cardsOf(run).slice(0, 2)).toEqual([
    [0, "EMOM A · intervalle 2 sur 3", asks, "down -10 50", "10/60 moves", "Pause"],
    [50, "EMOM A · intervalle 3 sur 3", asks, "down 50 110", "0/60 moves", "Pause"],
  ]);
  expect(ringsOf(run)).toEqual([
    [50, null],
    [110, "EMOM terminé / Note ton score dans Chalker"],
  ]);
  // The time of the interval, not of the EMOM.
  pause(run);
  expect(cardsOf(run)[0]?.slice(1, 5)).toEqual([
    "En pause · reste 0:50",
    "EMOM A · intervalle 2 sur 3",
    "Pause",
    "10/60",
  ]);
});

it("an EMOM done in turn tells the movement of each interval, or its rest", () => {
  const run = begin(emom(60, 2, [line("Burpee", [10], [], { intervalSeconds: 60 }), restLine(30)]));
  run.main();
  run.wait(3);
  expect(cardsOf(run).map(([at, , text]) => [at, text])).toEqual([
    [0, "10 Burpee"],
    [60, "Repos"],
    [90, "10 Burpee"],
    [120, "2 min · pas encore enregistrée"],
  ]);
});

it("the time of a For Time goes up to its cap; without one, nothing ends it nor rings", () => {
  const thruster = [line("Thruster", [21])];
  const run = begin(forTime(720, thruster));
  run.main();
  run.wait(3);
  run.wait(402);
  expect(cardsOf(run)[0]).toEqual([
    0,
    "For Time A · cap 12 min",
    "Thruster",
    "up -402 318",
    "402/720 moves",
    "Pause, Terminé",
  ]);
  expect(ringsOf(run)).toEqual([[318, "Cap atteint / Note ton score dans Chalker"]]);
  pause(run);
  expect(cardsOf(run)[0]?.[1]).toBe("En pause · 6:42");
  const open = begin(forTime(null, thruster), freeForm("Mobilité"));
  open.main();
  expect(ringsOf(open)).toEqual([[3, null]]);
  open.wait(3);
  expect(cardsOf(open)).toHaveLength(1);
  expect(cardsOf(open)[0]?.[4]).toBeNull();
  expect(ringsOf(open)).toEqual([]);
});

it("a question is answered in the app, and a part in words is told by its first line", () => {
  const run = begin(search());
  run.to(2);
  run.main();
  expect(cardsOf(run)).toEqual([[0, "Combien de reps en réserve ?", "Réponds dans Chalker", "À toi", null, ""]]);
  run.do((plan, progress, now) => runReserve(plan, progress, 0, now));
  const failed = begin(attempts());
  failed.to(4);
  failed.do(runFail);
  expect(cardsOf(failed)).toEqual([[0, "Back squat · série 3 sur 5", "Réponds dans Chalker", "À toi", null, ""]]);
  const words = begin(freeForm("Mobilité\nÉpaules"));
  expect(cardsOf(words)[0]?.slice(1, 3)).toEqual(["Libre A", "Mobilité"]);
});

it("« Ta séance » shows the step that waits, without its buttons", () => {
  const run = begin(superset(2));
  run.main();
  run.main();
  run.wait(3);
  run.wait(10);
  run.do((_, progress, now) => runHome(progress, now));
  expect(cardsOf(run)).toEqual([[0, "En pause · reste 0:20", "Plank · série 1 sur 2", "Pause", "10/30", ""]]);
});

it("each card has a key of its own, which its app works out again", () => {
  const run = begin(superset(2));
  run.main();
  run.main();
  const { plan, now } = run;
  const { cards } = runCards(plan, run.progress, now);
  expect(new Set(cards.map(({ key }) => key)).size).toBe(cards.length);
  for (const { at, key } of cards) {
    run.wait((at - run.now) / 1000);
    expect(cardKey(run.progress)).toBe(key);
  }
  run.main();
  const paused = begin(superset(2));
  paused.main();
  paused.main();
  const before = cardKey(paused.progress);
  expect(cardKey(pause(paused).progress)).not.toBe(before);
});
