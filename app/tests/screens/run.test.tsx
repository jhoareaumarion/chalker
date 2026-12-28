// @vitest-environment happy-dom
import { act } from "react";
import { createRoot, type Root } from "react-dom/client";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { App } from "../../src/App";
import { catalogues } from "../../src/catalogues";
import { readDraft, runDraft } from "../../src/data/sessionDrafts";
import { allMovements } from "../../src/data/shared";
import { followLogbook, logbook } from "../../src/logbook";
import { back, followLinks, open, places } from "../../src/navigation";
import { isOnScreen } from "../../src/onScreen";
import { newAthlete } from "../../src/rules/athlete";
import { addDays } from "../../src/rules/days";
import { Decimal } from "../../src/rules/decimal";
import type { Session, SessionPart } from "../../src/rules/session";
import type { Workout } from "../../src/rules/workout";
import type { RunCard, RunCards } from "../../src/run/cards";
import { theRun } from "../../src/run/openRun";
import type { CardPressed } from "../../src/run/phone";
import { sounds } from "../../src/run/sounds";
import { sessionInProgress } from "../../src/sessionInProgress";
import { Database, remove, save } from "../../src/storage/database";
import { newId } from "../../src/storage/ids";
import { freePath, IMPORTED, openFile, RESTORED } from "../../src/storage/open";
import type { Sqlite } from "../../src/storage/sqlite";
import {
  athletes,
  brandReadings,
  nights,
  records,
  sessionDrafts,
  sessionFeelings,
  sessions,
  workouts,
} from "../../src/storage/tables";
import { planTexts } from "../../src/texts/texts";
import {
  accessory,
  amrap,
  emom,
  forTime,
  line,
  movements as madeUp,
  quantity,
  record,
  restLine,
  session,
  set,
  strength,
} from "../comparison/made-up";
import { attempts, search, superset } from "../rules/runs";
import { nodeSqlite } from "../storage/node";

// A planned session done step by step, on the pages of the app and a real database.

const phone = vi.hoisted(() => ({ data: Promise.resolve() as Promise<unknown>, fails: false, screen: false }));
vi.mock("../../src/storage/storage", () => ({ database: () => phone.data, hasLogbook: async () => true }));
/** RunTimer.java: the notification of the run, and what Android answers. */
const timerPhone = vi.hoisted(() => ({
  shown: null as (Omit<RunCards, "cards"> & { run: string; again: boolean; cards: readonly RunCard[] }) | null,
  /** Without it, the app is alone, as when Android does not start the service. */
  starts: false,
  /** How often it was given cards. */
  given: 0,
  allowed: true,
  toAsk: false,
  answers: true,
  asked: 0,
  /** The number of the last press, and those the page answered. */
  pressed: 0,
  answered: [] as number[],
  presses: new Set<(pressed: CardPressed) => void>(),
}));
vi.mock("@capacitor/core", async (original) => {
  const state = () => ({ allowed: timerPhone.allowed, toAsk: timerPhone.toAsk });
  const timerPlugin = {
    show: async (shown: NonNullable<typeof timerPhone.shown>) => {
      if (!timerPhone.starts) throw new Error("Android does not start the service");
      timerPhone.given += 1;
      timerPhone.shown = shown;
    },
    leave: async () => {
      timerPhone.shown = null;
    },
    current: async () => ({ run: timerPhone.shown?.run ?? null }),
    notifications: async () => state(),
    askNotifications: async () => {
      Object.assign(timerPhone, { allowed: timerPhone.answers, toAsk: false, asked: timerPhone.asked + 1 });
      return state();
    },
    answered: async ({ id }: { id: number }) => void timerPhone.answered.push(id),
    goWithout: async () => {
      timerPhone.toAsk = false;
    },
    addListener: async (_: string, listener: (pressed: CardPressed) => void) => {
      timerPhone.presses.add(listener);
      return { remove: async () => void timerPhone.presses.delete(listener) };
    },
  };
  const core = await original<typeof import("@capacitor/core")>();
  const screen = {
    keepOn: async ({ on }: { on: boolean }) => {
      phone.screen = on;
    },
  };
  return {
    ...core,
    Capacitor: { ...core.Capacitor, isNativePlatform: () => true },
    registerPlugin: (name: string) =>
      name === "ScreenOn" ? screen : name === "RunTimer" ? timerPlugin : core.registerPlugin(name),
  };
});

const START = new Date("2026-12-24T18:30:00").getTime();
let data: Database;
let sqlite: Sqlite;
let root: Root;

const page = () => document.querySelector("#contenu") as HTMLElement;
const all = (selector: string) => [...page().querySelectorAll<HTMLElement>(selector)];
const textOf = (element: Element | null | undefined) =>
  element?.textContent
    ?.replaceAll(/[\u00a0\u202f]/g, " ")
    .replaceAll("’", "'")
    .trim() ?? "";
const named = (element: Element) => (element.getAttribute("aria-label") ?? textOf(element)).replaceAll("’", "'");
const title = () => textOf(page().querySelector("h1"));
const wait = (check: () => void | Promise<void>) => act(() => vi.waitFor(check, 4_000));
const shows = (expected: string) => wait(() => expect(title()).toBe(expected));
const says = (expected: string) => wait(() => expect(textOf(page())).toContain(expected));
const timer = () => textOf(page().querySelector(".run-timer"));
const step = () =>
  ["eyebrow", "run-name", "run-target"].map((name) => textOf(page().querySelector(`.run-card .${name}`)));

/** The time goes on, and the run looks at the clock. */
const goes = async (seconds: number) => {
  vi.setSystemTime(Date.now() + seconds * 1000);
  await act(async () => void document.dispatchEvent(new Event("visibilitychange")));
};

function button(name: string): HTMLButtonElement {
  const found = all("button").find((b) => named(b) === name || textOf(b.querySelector("strong")) === name);
  if (!found) throw new Error(`« ${name} » is not on « ${title()} »: ${textOf(page())}`);
  return found as HTMLButtonElement;
}
const tap = (name: string) => act(async () => button(name).click());
/** A second later, as a finger does. */
async function press(name: string) {
  await goes(1);
  await tap(name);
}

async function draw() {
  document.body.innerHTML = "<div></div>";
  root = createRoot(document.querySelector("div") as HTMLElement);
  await act(async () => root.render(<App />));
}

/** The app is stopped at once, then opened again `after` seconds. */
async function reopen(after: number) {
  await act(async () => root.unmount());
  vi.setSystemTime(Date.now() + after * 1000);
  logbook.set(null);
  while (places.get().length > 1) back();
  await draw();
  await act(() => followLogbook());
}

followLinks();

beforeEach(async () => {
  Object.assign(globalThis, { IS_REACT_ACT_ENVIRONMENT: true });
  vi.useFakeTimers({ toFake: ["Date"], now: START });
  window.scrollTo = () => {};
  sqlite = nodeSqlite();
  data = new Database(await openFile(sqlite));
  await data.addSeed(catalogues.movements, catalogues.aliases, new Date().toISOString());
  await data.write(save(athletes, newAthlete()));
  const write = data.write.bind(data);
  const writeIn = data.writeIn.bind(data);
  data.writeIn = async (...changes) => {
    if (phone.fails) throw new Error("The disk is full");
    return writeIn(...changes);
  };
  data.write = async (...changes) => {
    if (phone.fails) throw new Error("The disk is full");
    await write(...changes);
  };
  phone.data = Promise.resolve(data);
  Object.assign(timerPhone, {
    shown: null,
    given: 0,
    starts: false,
    allowed: true,
    toAsk: false,
    answers: true,
    asked: 0,
  });
  logbook.set(true);
  await draw();
});

afterEach(async () => {
  await act(async () => root.unmount());
  while (places.get().length > 1) back();
  vi.useRealTimers();
  await data.close();
});

/** Three back squats at 100 kg, twice. */
const force = () => strength([set("Back squat", 3, 100), set("Back squat", 3, 100)]);

/** Two rows of 12 at 50 kg, 2 min apart. */
const rows = () => accessory([line("Pendlay row", [12], [quantity("kg", 50)]), restLine(120)], { times: 2 });

/** A plan of today with these parts, whose movements are those of the phone. */
async function plan(parts: readonly SessionPart[], performedOn = "2026-12-24"): Promise<Session> {
  const ids = new Map([...(await allMovements(data)).values()].map(({ nameKey, id }) => [nameKey, id]));
  const own = <T extends { readonly movementId: string }>(line: T): T => {
    const movementId = ids.get(madeUp.get(line.movementId)?.nameKey ?? "");
    if (!movementId) throw new Error(`The phone has no movement ${line.movementId}`);
    return { ...line, movementId };
  };
  const planned = session(
    performedOn,
    parts.map((part) => ({
      ...part,
      movements: part.movements.map((line) =>
        line.movementId ? own(line as typeof line & { movementId: string }) : line,
      ),
      ...(part.type === "strength" && { sets: part.sets.map(own) }),
    })) as SessionPart[],
    { id: newId(), isPlanned: true },
  );
  await data.write(save(sessions, planned));
  return planned;
}

/** From the page of a plan to the first screen of its run. */
async function lead(planned: Session, first: RegExp | string) {
  await act(async () => open(`/sessions/${planned.id}`));
  await wait(() => expect(all("a.run-chip")).toHaveLength(1));
  await act(async () => all("a.run-chip")[0]?.click());
  await wait(() => expect(title()).toMatch(first));
}
/** To « Ta séance », without answering « Ton ressenti » when it is asked. */
async function openRun(planned: Session) {
  await lead(planned, /^(Ton ressenti|Ta séance)$/);
  if (title() === "Ton ressenti") await tap("Passer");
  await shows("Ta séance");
}
const saved = async (planned: Session) => (await data.find(sessions, planned.id)) as Session;
const kept = (planned: Session) => readDraft(data, runDraft(planned.id));
/** The progress is on the disk. */
const isKept = (planned: Session) => wait(async () => expect(await kept(planned)).not.toBeNull());

const workout = (startsAt: number, minutes: number): Workout => ({
  id: "watch",
  provider: "polar",
  sourceId: "1",
  sport: "strength_training",
  startsAt: new Date(startsAt).toISOString(),
  endsAt: new Date(startsAt + minutes * 60_000).toISOString(),
  durationSeconds: minutes * 60,
  averageHeartRate: 128,
  maximumHeartRate: 160,
  distanceMeters: null,
  zoneSeconds: null,
  zoneLowerLimits: null,
  zoneUpperLimits: null,
  heartRate: null,
  heartRateSource: null,
  device: null,
  sessionId: null,
  dismissedSessionId: null,
});

/** A watch app is known by where its reading is. */
const connectWatch = () =>
  data.write(save(brandReadings, { id: "polar", cursor: null, readAt: null, missedFrom: null, missedTo: null }));

it("the end of a run searches the workout that is not there yet, then offers it, only with a watch", async () => {
  await connectWatch();
  const planned = await plan([force()]);
  await toRecap(planned);
  await says("Synchronise ta montre avec Polar Flow, puis cherche ta séance.");
  await press("Chercher ma séance Polar");
  await says("Pas encore là. Polar peut mettre quelques minutes à l'envoyer.");
  await press("Réessayer");
  // It arrives while the page is open.
  await act(() => data.write(save(workouts, workout(START, 20))));
  await says("Associer la séance Polar de 18 h 30, 20 min");
  await press("Valider la séance");
  await wait(async () => expect((await data.find(workouts, "watch"))?.sessionId).toBe(planned.id));
});

it("says nothing of a watch at the end of a run without one, even with a workout on the phone", async () => {
  await data.write(save(workouts, workout(START, 20)));
  await toRecap(await plan([force()]));
  expect(textOf(page())).not.toContain("Montre");
});

/** Passes what comes before the set at this load. */
async function skipTo(load: string) {
  while (!all(".run-stepper strong").some((value) => textOf(value) === load)) {
    if (step()[0] === "Récupère") await press("Passer le repos");
    else await press("Passer la série");
  }
}

/** Does the two sets of `force`, to the summary. */
async function toRecap(planned: Session) {
  await openRun(planned);
  await press("Commencer");
  await press("Série terminée");
  await press("Série terminée");
  await shows("Récapitulatif");
}

it("a run saves the session as it was done, with its PR, its duration, its effort and its workout", async () => {
  const planned = await plan([force(), superset()]);
  await connectWatch();
  await data.write(save(workouts, workout(START, 20)));
  await openRun(planned);
  expect(textOf(page())).toContain("Disques pour la barre de 20 kg");
  await press("Commencer");
  expect(title()).toBe("Force A");
  expect(sessionInProgress.get()).toBe(planned.id);
  expect(phone.screen).toBe(true);
  await press("Série terminée");
  await press("Plus de kg, Back squat");
  await press("Série terminée");
  // The rest between the parts ends by itself.
  await goes(120);
  expect(title()).toBe("2× Renfo B");
  for (const rest of [90, 0]) {
    await press("Série terminée");
    await press("Lancer le chrono");
    await goes(3);
    expect(timer()).toBe("0:30");
    await goes(30);
    if (rest) await goes(rest);
  }
  await shows("Récapitulatif");
  await says("Associer la séance Polar de 18 h 30, 20 min");
  expect(textOf(page())).toContain("Musculation · moyenne 128 bpm");
  await act(async () => all("input[type=radio]")[6]?.click());
  await goes(780);
  await says("18 min · durée de la séance lancée");
  await press("Valider la séance");
  await wait(() => expect(places.get().at(-1)?.address).toBe(`/sessions/${planned.id}`));
  await says("1 nouveau PR enregistré !Back squat · 3RM 102,5 kg");

  const done = await saved(planned);
  expect(done).toMatchObject({ isPlanned: false, rpe: 7, durationSeconds: 1064, performedAt: "18:30:00" });
  const [lift, more] = done.parts;
  expect(lift?.type === "strength" && lift.sets.map(({ reps, loadKg }) => `${reps} × ${loadKg}`)).toEqual([
    "3 × 100",
    "3 × 102.5",
  ]);
  expect(more).toMatchObject({ type: "accessory", times: 2 });
  expect((await data.all(records)).map(({ reps, loadKg, sessionId }) => [reps, `${loadKg}`, sessionId])).toEqual([
    [3, "102.5", planned.id],
  ]);
  expect((await data.find(workouts, "watch"))?.sessionId).toBe(planned.id);
  expect(await data.all(sessionDrafts)).toEqual([]);
  expect(sessionInProgress.get()).toBeNull();
  expect(phone.screen).toBe(false);
  // Nothing leads back to the run.
  expect(places.get().some(({ address }) => address.endsWith("/run"))).toBe(false);
});

it("a set of max reps waits for its reps, and starts from those of the set before", async () => {
  const planned = await plan([accessory([line("Pull-up", [null, null, null], [], { maxUnit: "reps" })])]);
  await openRun(planned);
  await press("Commencer");
  expect(step()).toEqual(["À toi", "Pull-up", "Max reps"]);
  expect(textOf(page())).toContain("Note les reps que tu as faites.");
  expect(button("Série terminée").disabled).toBe(true);
  await press("Plus de reps, Pull-up");
  await press("Plus de reps, Pull-up");
  await press("Série terminée");
  expect(textOf(page().querySelector(".run-stepper strong"))).toBe("2");
  await press("Moins de reps, Pull-up");
  await press("Série terminée");
  // As many as before: nothing to change.
  await press("Série terminée");
  await shows("Récapitulatif");
  await says("2-1-1 · max");
  expect(textOf(page())).not.toContain("Ajusté");
  await press("Valider la séance");
  await wait(async () => expect((await saved(planned)).isPlanned).toBe(false));
  const [part] = (await saved(planned)).parts;
  expect(part?.type === "accessory" && part.movements.map(({ reps, maxUnit }) => [reps, maxUnit])).toEqual([
    [2, "reps"],
    [1, "reps"],
    [1, "reps"],
  ]);
});

it("a finger that bounces does not end the rest that its set began", async () => {
  const planned = await plan([rows()]);
  await openRun(planned);
  await press("Commencer");
  await press("Série terminée");
  await tap("Passer le repos");
  expect(timer()).toBe("2:00");
  await press("Passer le repos");
  expect(timer()).toBe("0:03");
});

it("the app stopped in a rest opens on it again, with the time that is left", async () => {
  const planned = await plan([rows()]);
  await openRun(planned);
  await press("Commencer");
  await press("Plus de kg, Pendlay row");
  await press("Série terminée");
  await isKept(planned);
  await reopen(45);
  expect(sessionInProgress.get()).toBe(planned.id);
  await shows("2× Renfo A");
  expect([step()[0], timer()]).toEqual(["Récupère", "1:15"]);
  expect(textOf(page())).toContain("Chalker s'était arrêtéTon repos a continué.");
  await goes(75);
  expect(textOf(page())).not.toContain("Chalker s'était arrêté");
  expect(step()[0]).toBe("À toi");
  await press("Série précédente");
  expect(all(".run-stepper strong").map(textOf)).toEqual(["12", "52,5"]);
  // Back asks, and Accueil is under the session.
  expect(places.get().map(({ address }) => address)).toEqual([
    "/",
    `/sessions/${planned.id}`,
    `/sessions/${planned.id}/run`,
  ]);
});

it("a rest that ended while the app was stopped is said, and the hold after it waits for the athlete", async () => {
  const planned = await plan([rows()]);
  await openRun(planned);
  await press("Commencer");
  await press("Série terminée");
  await isKept(planned);
  await reopen(3 * 3600);
  await shows("2× Renfo A");
  await says("Ton repos est fini. Reprends quand tu veux.");
  expect([step()[0], timer()]).toEqual(["À toi", ""]);
  // Stopped again before anything is done, it still says it.
  await isKept(planned);
  await press("Série terminée");
  expect(textOf(page())).not.toContain("Chalker s'était arrêté");
  expect(title()).toBe("Récapitulatif");
});

it("the clock of the phone going back takes nothing from the rest, and midnight is a second as another", async () => {
  vi.setSystemTime(new Date("2026-12-24T23:58:30"));
  const planned = await plan([rows()]);
  await openRun(planned);
  await press("Commencer");
  await press("Série terminée");
  await goes(10);
  expect(timer()).toBe("1:50");
  await goes(-3600);
  expect(timer()).toBe("1:50");
  await goes(3600);
  // An hour more is one that has passed: nothing tells it from a phone that slept.
  await says("Ton repos est fini");
  await press("Série terminée");
  await shows("Récapitulatif");
  await press("Valider la séance");
  await wait(async () => expect((await saved(planned)).isPlanned).toBe(false));
  expect((await saved(planned)).performedOn).toBe("2026-12-24");
});

it("back asks before the run is left, and what it kept goes with it", async () => {
  const planned = await plan([rows()]);
  await openRun(planned);
  await press("Commencer");
  await press("Série terminée");
  await isKept(planned);
  await act(async () => back());
  expect(all("dialog[open]")).toHaveLength(1);
  await tap("Continuer la séance");
  expect(all("dialog[open]")).toHaveLength(0);
  expect(title()).toBe("2× Renfo A");
  await press("Quitter");
  phone.fails = true;
  await tap("Quitter sans enregistrer");
  await says("Erreur inattendue");
  phone.fails = false;
  await tap("Quitter sans enregistrer");
  await wait(() => expect(places.get().at(-1)?.address).toBe(`/sessions/${planned.id}`));
  expect(await kept(planned)).toBeNull();
  expect((await saved(planned)).isPlanned).toBe(true);
  expect([sessionInProgress.get(), theRun.get(), phone.screen]).toEqual([null, null, false]);
});

it("back goes from the summary to the parts, and from the duration to the summary", async () => {
  const planned = await plan([force()]);
  await toRecap(planned);
  await press(
    all("button")
      .map(named)
      .find((name) => name.endsWith("la durée")) ?? "",
  );
  await shows("Durée de la séance");
  await act(async () => back());
  await shows("Récapitulatif");
  await press(
    all("button")
      .map(named)
      .find((name) => name.endsWith("la durée")) ?? "",
  );
  await tap("Enregistrer la durée");
  await shows("Récapitulatif");
  await act(async () => back());
  await shows("Ta séance");
  await press("Reprendre");
  await shows("Récapitulatif");
});

it("a session that could not be written is still there to save", async () => {
  const planned = await plan([force()]);
  await toRecap(planned);
  await goes(60);
  phone.fails = true;
  await press("Valider la séance");
  await says("Erreur inattendue");
  expect((await saved(planned)).isPlanned).toBe(true);
  expect(await kept(planned)).not.toBeNull();
  phone.fails = false;
  await goes(600);
  await press("Valider la séance");
  await wait(async () => expect((await saved(planned)).isPlanned).toBe(false));
  // The second try does not make the session longer.
  expect((await saved(planned)).durationSeconds).toBe(63);
  expect(await data.all(records)).toHaveLength(1);
});

it("nothing done is not saved, and the athlete goes back to the parts", async () => {
  const planned = await plan([force()]);
  await openRun(planned);
  await press("Commencer");
  for (const _ of [1, 2]) await press("Passer la série");
  while (title() !== "Récapitulatif") await press("Passer la série");
  await press("Valider la séance");
  await says("Rien n'est fait : la séance reste planifiée.");
  await press("Revenir aux parties");
  await shows("Ta séance");
});

it("a run whose plan was changed begins again, and says why", async () => {
  const planned = await plan([force()]);
  await openRun(planned);
  await press("Commencer");
  await press("Série terminée");
  await isKept(planned);
  await data.write(save(sessions, { ...planned, notes: "Plus tard", updatedAt: "2026-12-24T17:00:00.000Z" }));
  await reopen(10);
  expect(places.get()).toHaveLength(1);
  await openRun(planned);
  expect(textOf(page())).toContain("La séance a été modifiée depuis le début : reprends-la.");
  await press("Commencer");
  expect(step()[0]).toBe("À toi");
  // Said once: what is kept now is of this plan.
  await wait(async () => expect(await kept(planned)).toContain("2026-12-24T17:00:00.000Z"));
});

it.each([
  ["nonsense", "[]"],
  ["another version", JSON.stringify({ version: 99, at: 1, progress: { parts: [] } })],
])("a progress that cannot be read, %s, holds nobody back", async (_, content) => {
  const planned = await plan([force()]);
  await data.write(save(sessionDrafts, { id: runDraft(planned.id), content }));
  await reopen(1);
  expect(places.get()).toHaveLength(1);
  await openRun(planned);
  expect(textOf(page())).toContain("Chalker n'a pas pu reprendre ta progression : la séance repart du début.");
  await act(async () => back());
  await wait(async () => expect(await kept(planned)).toBeNull());
});

it("a run of another day is not opened again, « Lancer » leads to it; one of a session gone is thrown away", async () => {
  const planned = await plan([force()]);
  await openRun(planned);
  await press("Commencer");
  await press("Série terminée");
  await isKept(planned);
  await reopen(2 * 86_400);
  expect(places.get()).toHaveLength(1);
  await openRun(planned);
  await press("Reprendre");
  expect(title()).toBe("Force A");
  await data.write(remove(sessions, planned.id));
  await reopen(1);
  expect(places.get()).toHaveLength(1);
  expect(await data.all(sessionDrafts)).toEqual([]);
});

/** Types in the field with this name, as React hears it. */
async function type(name: string, value: string) {
  const labelled = all("label")
    .find((label) => textOf(label) === name)
    ?.getAttribute("for");
  const input = labelled ? document.getElementById(labelled) : page().querySelector(`input[aria-label="${name}"]`);
  if (!(input instanceof HTMLInputElement))
    throw new Error(`No field « ${name} » on « ${title()} »: ${textOf(page())}`);
  await act(async () => {
    Object.getOwnPropertyDescriptor(HTMLInputElement.prototype, "value")?.set?.call(input, value);
    input.dispatchEvent(new Event("input", { bubbles: true }));
  });
}
const choose = (name: string) =>
  act(async () => (all("label").find((label) => textOf(label) === name) as HTMLLabelElement).click());
const field = (name: string) => {
  const labelled = all("label")
    .find((label) => textOf(label) === name)
    ?.getAttribute("for");
  return (document.getElementById(labelled ?? "") as HTMLInputElement | null)?.value;
};

it("a Force, an AMRAP and a Renfo are run together, and the AMRAP keeps its score", async () => {
  const wod = amrap(600, [line("Wall ball", [15], [quantity("kg", 9)]), line("Burpee", [10])]);
  const planned = await plan([force(), wod, rows()]);
  await openRun(planned);
  await press("Commencer");
  await press("Série terminée");
  await press("Série terminée");
  expect(textOf(page())).toContain("Puis AMRAP B");
  await goes(120);
  expect([title(), ...step(), timer()]).toEqual([
    "AMRAP B",
    "À toi",
    "AMRAP 10 min",
    "Le plus de tours possible",
    "10:00",
  ]);
  expect(textOf(page())).toContain("Un tour15 Wall ball – 9 kg10 Burpee");
  expect(all(".run-row")).toHaveLength(0);
  await press("Lancer le chrono");
  expect([...step(), timer()]).toEqual(["Prêt ?", "AMRAP 10 min", "", "3"]);
  // A tap meant for « Partir maintenant » as the countdown ends does not end the WOD.
  await goes(3);
  await tap("Terminé");
  expect([step()[0], timer()]).toEqual(["À toi", "10:00"]);
  await goes(200);
  await press("Pause");
  expect([step()[0], timer()]).toEqual(["En pause", "6:39"]);
  await goes(100);
  // The second tap of a finger that bounced does not pause again.
  await tap("Reprendre");
  await tap("Pause");
  expect(step()[0]).toBe("À toi");
  await goes(399);
  // The rest before the last part, and the score after it.
  expect([title(), step()[0], timer()]).toEqual(["AMRAP B", "Récupère", "2:00"]);
  await goes(120);
  await press("Série terminée");
  await goes(120);
  await press("Série terminée");
  await shows("Ton score");
  await press("Continuer");
  expect(textOf(page().querySelector("[role=alert]"))).toBe(
    "Il manque 1 score.AMRAP B · 10 min : Indique au moins un tour complet ou une rep.",
  );
  expect(document.activeElement?.getAttribute("role")).toBe("alert");
  await act(async () => all("[role=alert] a")[0]?.click());
  expect(document.activeElement?.getAttribute("aria-label")).toBe("Tours complets");
  await type("Tours complets", "6");
  await type("Burpee", "11");
  await press("Continuer");
  expect(textOf(page())).toContain("Burpee : un nombre entier de 0 à 10.");
  await type("Burpee", "7");
  expect(textOf(page().querySelector("output"))).toBe("7");
  await press("Continuer");
  await shows("Récapitulatif");
  // Corrected before it is saved.
  await press("Revenir au score");
  await type("Tours complets", "5");
  await press("Continuer");
  expect(textOf(page())).toContain("5t + 7");
  await press("Valider la séance");
  await wait(async () => expect((await saved(planned)).isPlanned).toBe(false));
  expect((await saved(planned)).parts[1]).toMatchObject({
    type: "amrap",
    rounds: 5,
    extraReps: 7,
    lastRoundReps: [0, 7],
  });
});

it("a For Time notes its time, which can be corrected, and its cap the reps that are missing", async () => {
  const planned = await plan([forTime(720, [line("Burpee", [50])]), forTime(60, [line("Burpee", [30])])]);
  await openRun(planned);
  await press("Commencer");
  await press("Lancer le chrono");
  await press("Partir maintenant");
  await goes(401);
  await press("Terminé");
  expect(step()[0]).toBe("Récupère");
  await goes(120);
  await press("Lancer le chrono");
  await goes(3);
  await goes(60);
  await shows("Ton score");
  expect(field("Temps")).toBe("6:42");
  expect(textOf(page())).toContain("Ton chrono s'est arrêté à 6:42. Corrige-le si besoin.");
  await type("Temps", "1750");
  expect(field("Temps")).toBe("17:50");
  await press("Continuer");
  expect(textOf(page())).toContain("Il manque 2 scores.");
  await type("Temps", "640");
  await type("Reps manquantes", "12");
  await isKept(planned);
  await reopen(30);
  await shows("Ton score");
  expect([field("Temps"), field("Reps manquantes")]).toEqual(["6:40", "12"]);
  await press("Continuer");
  // The second tap of a finger that bounced does not save.
  await tap("Valider la séance");
  expect(title()).toBe("Récapitulatif");
  await goes(1);
  await act(async () => back());
  await shows("Ton score");
  await act(async () => back());
  await shows("Ta séance");
  await press("Reprendre");
  await press("Continuer");
  await press("Valider la séance");
  await wait(async () => expect((await saved(planned)).isPlanned).toBe(false));
  expect((await saved(planned)).parts).toMatchObject([
    { outcome: "finished", timeSeconds: 400, repsMissing: null },
    { outcome: "capped", timeSeconds: null, repsMissing: 12 },
  ]);
});

it("the phone locked, then the app stopped, during an EMOM: its interval and its end are right", async () => {
  const planned = await plan([emom(60, 10, [line("Russian kettlebell swing", [12])])]);
  await openRun(planned);
  await press("Commencer");
  await press("Lancer le chrono");
  // Locked during the countdown: it has begun without the athlete looking.
  await goes(3 + 202);
  expect([textOf(page().querySelector(".run-head .tag")), timer()]).toEqual(["Intervalle 4 sur 10", "0:38"]);
  expect(textOf(page())).toContain("Ton EMOM a continué.");
  await isKept(planned);
  await reopen(60);
  await shows("EMOM A");
  expect([textOf(page().querySelector(".run-head .tag")), timer()]).toEqual(["Intervalle 5 sur 10", "0:38"]);
  await reopen(3600);
  await shows("Ton score");
  expect(textOf(page())).toContain("Chalker s'était arrêtéTon EMOM est terminé. Note ton score.");
  // The sum of its sets, which is of one interval.
  expect(field("Résultat")).toBe("12");
  await type("Résultat", "118");
  expect(textOf(page())).toContain("Chalker s'était arrêté");
  await press("Continuer");
  await press("Valider la séance");
  await wait(async () => expect((await saved(planned)).isPlanned).toBe(false));
  expect((await saved(planned)).parts[0]).toMatchObject({ totalReps: 118 });
});

it("an AMRAP in words, one whose rounds are its sets, and those in max ask their own score", async () => {
  const planned = await plan([
    amrap(60, [], { description: "10 burpees\n200 m run" }),
    amrap(60, [line("Burpee", [5, 5, 5])]),
    amrap(60, [line("Burpee", [null])]),
    amrap(60, [line("Row erg", [null]).map((set) => ({ ...set, maxUnit: "cal" }))]),
  ]);
  await openRun(planned);
  await press("Commencer");
  expect(textOf(page())).toContain("10 burpees200 m run");
  for (const last of [false, false, false, true]) {
    await press("Lancer le chrono");
    await goes(3);
    await goes(60);
    if (!last) await goes(120);
  }
  await shows("Ton score");
  await type("Reps en plus", "4");
  await choose("Tour complet");
  await type("Reps en tout", "31");
  await press("Continuer");
  expect(textOf(page())).toContain("Max cal : Indique ton score.");
  await type("Calories en tout", "87");
  await press("Continuer");
  await press("Valider la séance");
  await wait(async () => expect((await saved(planned)).isPlanned).toBe(false));
  expect((await saved(planned)).parts).toMatchObject([
    { rounds: 0, extraReps: 4 },
    { rounds: 3, extraReps: 0 },
    { rounds: 0, extraReps: 31 },
    { rounds: 0, extraReps: 87, movements: [{ maxUnit: "cal" }] },
  ]);
});

it("a failed attempt is told, and a lighter one is offered", async () => {
  const planned = await plan([attempts()]);
  await openRun(planned);
  await press("Commencer");
  await skipTo("100");
  await press("Échec");
  expect(all(".alert-warn")).toHaveLength(1);
  const lighter = all(".alert-warn button").map(named);
  expect(lighter.length).toBeGreaterThan(1);
  expect(lighter.at(-1)).toBe("Arrêter ce lift");
});

it("a proposed PR session is run: a load fails, a lower one too, the lift is stopped, and the PR made before is saved", async () => {
  const lift = [...(await allMovements(data)).values()].find(({ name }) => name === "Back squat")?.id ?? "";
  await data.write(save(records, { ...record("Back squat", 1, 100, "2026-12-01"), movementId: lift }));
  await act(async () => open(`/prs/session/${lift}/1`));
  await shows("Quels lifts ?");
  await says("À battre : 100 kg");
  await press("Voir la séance");
  await shows("Ta séance");
  await says("Planifier");
  await press("Planifier");
  await says("Planifiée");
  const [planned] = (await data.all(sessions)) as [Session];
  await openRun(planned);
  await press("Commencer");
  const heavier = async () => {
    for (const _ of [1, 2]) await press("Plus de kg, Back squat");
  };
  const rested = async () => {
    while (step()[0] === "Récupère") await press("Passer le repos");
  };
  await skipTo("100");
  await heavier();
  await press("Série terminée");
  await rested();
  await heavier();
  await press("Échec");
  await says("Échec à 110 kg");
  await press("Baisser à 107,5 kg (−2,5 %)");
  await rested();
  expect(all(".run-stepper strong").map(textOf)).toEqual(["1", "107,5"]);
  await press("Échec");
  await press("Arrêter ce lift");
  await shows("Récapitulatif");
  await press("Valider la séance");
  await says("1 nouveau PR enregistré !Back squat · 1RM 105 kg");

  const [done] = (await saved(planned)).parts;
  expect(
    done?.type === "strength" &&
      done.sets.filter(({ isWarmup }) => !isWarmup).map(({ loadKg, failed }) => `${loadKg}${failed ? " failed" : ""}`),
  ).toEqual(["105", "110 failed", "107.5 failed"]);
  expect((await data.all(records)).map(({ reps, loadKg, sessionId }) => [reps, `${loadKg}`, sessionId])).toEqual([
    [1, "100", null],
    [1, "105", planned.id],
  ]);
});

it("the search of a first max asks what was left, and its best set becomes the PR", async () => {
  const planned = await plan([search()]);
  await openRun(planned);
  await press("Commencer");
  await skipTo("25");
  await press("Série terminée");
  expect(textOf(page())).toContain("Combien de reps aurais-tu encore pu faire ?");
  // Stopped on the question, it is asked again.
  await isKept(planned);
  await reopen(20);
  await says("Combien de reps aurais-tu encore pu faire ?");
  await press(named(all("fieldset button")[1] as Element));
  while (title() !== "Récapitulatif") await press(textOf(page().querySelector(".run-main")));
  await says("Il devient ton PR quand la séance est validée.");
  await press("Valider la séance");
  await wait(async () => expect(await data.all(records)).toHaveLength(1));
});

it("the set before is taken back over the rest it began, to be done again", async () => {
  const planned = await plan([rows()]);
  await openRun(planned);
  await press("Commencer");
  await press("Plus de reps, Pendlay row");
  await press("Série terminée");
  expect(step()[0]).toBe("Récupère");
  await press("Série précédente");
  expect([step()[0], timer()]).toEqual(["À toi", ""]);
  expect(textOf(all(".run-stepper strong")[0])).toBe("13");
  expect(button("Série précédente").disabled).toBe(true);
});

/** 35 nights, the last 7 of which have a low RMSSD. */
const lowNights = () =>
  data.write(
    ...Array.from({ length: 35 }, (_, i) => {
      const wakeDate = addDays("2026-12-24", -i);
      const bed = new Date(`${addDays(wakeDate, -1)}T23:00:00`).toISOString();
      return save(nights, {
        id: `night-${i}`,
        provider: "polar",
        wakeDate,
        sourceIds: [String(i)],
        startsAt: bed,
        endsAt: new Date(`${wakeDate}T07:00:00`).toISOString(),
        durationSeconds: 7.5 * 3600,
        meanRmssd: i < 7 ? 63 : 60 + (i % 5) * 3,
        meanHeartRate: 52,
      });
    }),
  );

it("low nights offer a lighter session, which is the one that is run, saved and opened again", async () => {
  const planned = await plan([force()]);
  await lowNights();
  await openRun(planned);
  expect(textOf(page())).toContain("VFC basse sur 7 nuits");
  await press(named(all(".actionbar .btn-primary")[0] as Element));
  expect(textOf(page())).toContain("Ce qui a changé");
  await press("Annuler l'ajustement");
  expect(textOf(page())).not.toContain("Ce qui a changé");
  await press("Alléger la séance");
  await press("Commencer");
  expect(all(".run-stepper strong").map(textOf)).toEqual(["3", "75"]);
  await press("Série terminée");
  await isKept(planned);
  await reopen(5);
  await shows("Force A");
  expect(all(".run-stepper strong").map(textOf)).toEqual(["3", "75"]);
  await press("Série terminée");
  await press("Valider la séance");
  await wait(async () => expect((await saved(planned)).isPlanned).toBe(false));
  const [part] = (await saved(planned)).parts;
  expect(part?.type === "strength" && part.sets.map(({ loadKg }) => `${loadKg}`)).toEqual(["75", "75"]);
});

const usualNights = async () =>
  data.write(...(await data.all(nights)).map((night) => save(nights, { ...night, meanRmssd: 66 })));
const settled = () => act(() => new Promise((resolve) => setTimeout(resolve, 200)));

it("shows the nights that arrive while « Ta séance » is open, with their watch, and keeps them past midnight", async () => {
  await openRun(await plan([force()]));
  expect(page().querySelector(".prep-fold")).toBeNull();
  await act(lowNights);
  await says("VFC basse sur 7 nuits");
  expect(textOf(page().querySelector(".prep-fold .data-source"))).toBe("Polar");
  expect(named(all(".actionbar .btn-primary")[0] as Element)).toBe("Alléger la séance");
  // The next day the run goes on with what it began with.
  await goes(24 * 3600);
  await act(usualNights);
  await settled();
  expect(textOf(page())).toContain("VFC basse sur 7 nuits");
});

it("a night moves nothing once an adjustment was taken or refused, nor once the run is begun", async () => {
  await lowNights();
  await openRun(await plan([force()]));
  const card = () => textOf(page().querySelector(".prep-fold"));
  const actions = () => all(".actionbar button").map(named);
  const moves = async () => {
    const before = [card(), textOf(page()), actions()];
    await act(usualNights);
    await settled();
    expect([card(), textOf(page()), actions()]).toEqual(before);
    await act(lowNights);
    await settled();
  };
  await press("Alléger la séance");
  await moves();
  await press("Annuler l'ajustement");
  await moves();
  await press("Commencer quand même");
  await act(usualNights);
  await settled();
  expect(all(".run-stepper strong").map(textOf)).toEqual(["3", "100"]);
  await press("Série terminée");
  await press("Série terminée");
  await press("Revenir aux parties");
  await shows("Ta séance");
  expect(page().querySelector(".prep-fold")).toBeNull();
});

/** Sessions of an hour rated 5, one in each of the 4 blocks of 7 days before, and these squats yesterday. */
async function aHeavyWeek() {
  const done = (day: string, rating: number | null, sets = 1) =>
    plan([strength(Array.from({ length: sets }, () => set("Back squat", 5, 100)))], day).then((planned) =>
      data.write(
        save(sessions, { ...planned, isPlanned: false, rpe: rating, durationSeconds: 3600, durationSource: "typed" }),
      ),
    );
  for (const age of [34, 21, 14, 7]) await done(addDays("2026-12-24", -age), 5);
  await done("2026-12-23", 9, 20);
  await done("2026-12-23", null, 20);
}

describe("« À savoir » before the session", () => {
  const summary = () => textOf(page().querySelector(".prep-fold summary"));
  const found = () => all(".prep-fold .prep-finding").map(textOf);
  /** The sign before each finding, with its colour. */
  const signs = () =>
    all(".prep-fold .prep-finding .prep-mark").map(
      (mark) => `${mark.querySelector("use")?.getAttribute("href")?.split("#")[1]} ${mark.getAttribute("class")}`,
    );
  const fold = () => page().querySelector<HTMLDetailsElement>(".prep-fold");

  it("shows without a watch, open, with the muscles then the load, and lasts until the run is begun", async () => {
    await aHeavyWeek();
    const planned = await plan([force()]);
    await openRun(planned);
    expect(fold()?.open).toBe(true);
    expect(textOf(page().querySelector(".prep-title"))).toBe("À savoir");
    expect(summary()).toContain("2 points sortent de l'ordinaire");
    expect(found()).toEqual([
      "Quadriceps, fessiers et 2 autres encore chargésQuadriceps, fessiers, ischio-jambiers et lombaires : fatigue estimée élevée, et Back squat au programme",
      "Ta plus grosse charge depuis 5 semaines540 UA sur 7 jours, +80 % vs 4 sem.",
    ]);
    expect(textOf(page())).toContain("Estimé d'après tes séances notées. C'est toi qui choisis.");
    await toRecap(planned);
    await press("Revenir aux parties");
    await shows("Ta séance");
    expect(fold()).toBeNull();
  });

  it("opens a normal session of the nights, which it does not change", async () => {
    await lowNights();
    await data.write(...(await data.all(nights)).map((night) => save(nights, { ...night, meanRmssd: 66 })));
    await aHeavyWeek();
    await openRun(await plan([force()]));
    expect(fold()?.open).toBe(true);
    expect(textOf(page().querySelector(".prep-title"))).toBe("Séance normale");
    expect(summary()).toContain("· 2 points à savoir");
    expect(textOf(page())).toContain("À savoir");
    expect(all(".actionbar button").map(named)).toEqual(["Commencer"]);
  });

  it("says nothing of the muscles of a plan that an active recovery replaces", async () => {
    await aHeavyWeek();
    await data.write(
      ...Array.from({ length: 35 }, (_, i) => {
        const wakeDate = addDays("2026-12-24", -i);
        return save(nights, {
          id: `night-${i}`,
          provider: "polar",
          wakeDate,
          sourceIds: [String(i)],
          startsAt: new Date(`${addDays(wakeDate, -1)}T23:00:00`).toISOString(),
          endsAt: new Date(`${wakeDate}T07:00:00`).toISOString(),
          durationSeconds: 7.5 * 3600,
          meanRmssd: i < 7 ? 40 : 60 + (i % 5) * 3,
          meanHeartRate: 52,
        });
      }),
    );
    await openRun(await plan([force()]));
    expect(found().join()).toContain("encore chargés");
    await press("Passer en récup active");
    expect(found().join()).not.toContain("encore chargés");
    expect(found().join()).toContain("Ta plus grosse charge");
  });

  /** The nights of `lowNights` with a usual RMSSD, and these hours and heart rate by the age of the night. */
  async function steadyNights(hours: (age: number) => number, heartRate: (age: number) => number = () => 52) {
    await lowNights();
    await data.write(
      ...(await data.all(nights)).map((night) => {
        const age = Number(night.id.slice("night-".length));
        return save(nights, {
          ...night,
          meanRmssd: age < 7 ? 66 : night.meanRmssd,
          durationSeconds: hours(age) * 3600,
          meanHeartRate: heartRate(age) + (age % 2),
        });
      }),
    );
  }

  it("says the short nights and the fast heart of a normal session, which it does not change", async () => {
    await steadyNights(
      (age) => (age > 0 && age < 4 ? 5.5 : 7.5),
      (age) => (age < 7 ? 58 : 52),
    );
    await openRun(await plan([force()]));
    expect(textOf(page().querySelector(".prep-title"))).toBe("Séance normale");
    expect(summary()).toContain("· 2 points à savoir");
    expect(found().slice(-2)).toEqual([
      "3 nuits courtes sur les 4 dernières5h30, 5h30 et 5h30 · habituel 7h30",
      "Ton cœur bat plus vite la nuit58 bpm sur 7 nuits · habituel 52–\u206053 bpm",
    ]);
    expect(all(".actionbar button").map(named)).toEqual(["Commencer"]);
  });

  it("says a short last night once in an active recovery too, which it does not decide", async () => {
    await steadyNights((age) => (age < 3 ? 5.5 : 7.5));
    await data.write(
      ...(await data.all(nights)).map((night) =>
        save(nights, { ...night, meanRmssd: Number(night.id.slice("night-".length)) < 7 ? 40 : night.meanRmssd }),
      ),
    );
    await openRun(await plan([force()]));
    expect(textOf(page().querySelector(".prep-title"))).toBe("Passe en récup active");
    expect(found().join()).toContain("5h30 de sommeil · habituel 7h303e nuit courte sur les 4 dernières");
    expect(found().join()).not.toContain("nuits courtes");
    expect(textOf(page())).not.toContain("À savoir");
    // The short night is out of the ordinary and decides nothing here: neither a check nor an arrow (#1322).
    expect(signs()).toEqual(["i-down icon prep-mark prep-mark-down", "i-info icon prep-mark"]);
  });

  it("puts no check beside an RMSSD above the usual values", async () => {
    await lowNights();
    await data.write(
      ...(await data.all(nights)).map((night) =>
        save(nights, { ...night, meanRmssd: Number(night.id.slice("night-".length)) < 7 ? 90 : night.meanRmssd }),
      ),
    );
    await openRun(await plan([force()]));
    expect(textOf(page().querySelector(".prep-title"))).toBe("Séance normale");
    expect(found()[0]).toContain("Ta VFC est au-dessus de tes valeurs");
    expect(signs()).toEqual(["i-info icon prep-mark", "i-check icon prep-mark prep-mark-ok"]);
  });

  it("joins the count to last night when it decides, without saying it again", async () => {
    await steadyNights((age) => (age < 3 ? 5.5 : 7.5));
    await openRun(await plan([force()]));
    expect(textOf(page().querySelector(".prep-title"))).toBe("Allège le WOD");
    expect(found()[0]).toContain("5h30 de sommeil · habituel 7h303e nuit courte sur les 4 dernières");
    expect(found().join()).not.toContain("nuits courtes");
    expect(textOf(page())).not.toContain("À savoir");
  });

  it("is left out when nothing is out of the ordinary, or for the plan of a day gone by", async () => {
    await openRun(await plan([force()]));
    expect(page().querySelector(".prep-fold")).toBeNull();
    await aHeavyWeek();
    await lead(await plan([force()], "2026-12-23"), "Ta séance");
    expect(page().querySelector(".prep-fold")).toBeNull();
  });
});

it("a session that is deleted takes its run away", async () => {
  const planned = await plan([force()]);
  await openRun(planned);
  await press("Commencer");
  await isKept(planned);
  await act(async () => open(`/sessions/${planned.id}/delete`));
  await wait(() => expect(all(".btn-danger-solid")).toHaveLength(1));
  await act(async () => all(".btn-danger-solid")[0]?.click());
  await wait(async () => expect(await data.find(sessions, planned.id)).toBeNull());
  expect(await data.all(sessionDrafts)).toEqual([]);
});

/** Taps a number of a scale of « Ton ressenti », or what takes the answer back with "". */
const answer = (scale: 0 | 1, value: number | "") =>
  act(async () => all("fieldset.feel")[scale]?.querySelector<HTMLInputElement>(`input[value="${value}"]`)?.click());
const chosen = () => all("fieldset.feel .feel-item input:checked").map((input) => (input as HTMLInputElement).value);
const feelLine = () => textOf(page().querySelector(".feel-line > span"));
/** What is kept of the answers, by session. */
const feelings = async () =>
  (await data.all(sessionFeelings)).map(({ id, fatigue, soreness }) => ({ id, fatigue, soreness }));

/** From « Ta séance » of a plan of `force` to its saved session. */
async function finish(planned: Session) {
  // « Commencer », or « Commencer quand même » under a suggestion.
  await press(named(all(".actionbar button").at(-1) as Element));
  await press("Série terminée");
  await press("Série terminée");
  await press("Valider la séance");
  await wait(async () => expect((await saved(planned)).isPlanned).toBe(false));
}

describe("fatigue and soreness before the session", () => {
  it("are asked first, with nothing chosen, shown on « Ta séance » to be changed, and saved with the session", async () => {
    const planned = await plan([force()]);
    await lowNights();
    await lead(planned, "Ton ressenti");
    // Nothing of the nights before the answers.
    expect(textOf(page())).not.toContain("VFC");
    expect(textOf(page())).toContain("Si ta fatigue ou tes courbatures sont fortes, ton renfo ne monte pas");
    expect(chosen()).toEqual([]);
    expect(button("Passer")).toBeDefined();

    await answer(0, 4);
    await answer(1, 2);
    expect(chosen()).toEqual(["4", "2"]);
    await tap("Continuer");
    await shows("Ta séance");
    expect(feelLine()).toBe("Fatigue 4/10 · Courbatures 2/6");
    expect(textOf(page())).toContain("VFC basse sur 7 nuits");

    await press("Modifier");
    expect(title()).toBe("Ton ressenti");
    expect(chosen()).toEqual(["4", "2"]);
    await answer(0, 7);
    // The back button of Android leads to « Ta séance », which keeps what was changed.
    await act(async () => back());
    await shows("Ta séance");
    expect(feelLine()).toBe("Fatigue 7/10 · Courbatures 2/6");
    expect(await feelings()).toEqual([]);

    await finish(planned);
    expect(await feelings()).toEqual([{ id: planned.id, fatigue: 7, soreness: 2 }]);
  });

  it("keep a 0 as an answer, and a question left out as none", async () => {
    const planned = await plan([force()]);
    await lead(planned, "Ton ressenti");
    await answer(0, 0);
    await answer(1, 3);
    await answer(1, "");
    expect(chosen()).toEqual(["0"]);
    await tap("Continuer");
    expect(feelLine()).toBe("Fatigue 0/10");
    await finish(planned);
    expect(await feelings()).toEqual([{ id: planned.id, fatigue: 0, soreness: null }]);
  });

  it("can be passed, then noted, and nothing is kept when nothing is answered", async () => {
    const planned = await plan([force()]);
    await openRun(planned);
    expect(feelLine()).toBe("Ressenti non noté");
    await press("Noter");
    await answer(1, 1);
    await answer(1, "");
    await press("Passer");
    expect(feelLine()).toBe("Ressenti non noté");
    await finish(planned);
    expect(await feelings()).toEqual([]);
  });

  it("are not taken by a second tap that begins the run", async () => {
    await lead(await plan([force()]), "Ton ressenti");
    await tap("Passer");
    await tap("Commencer");
    expect(title()).toBe("Ta séance");
  });

  it("are kept with the run that is stopped, and are no more asked nor shown", async () => {
    const planned = await plan([force()]);
    await lead(planned, "Ton ressenti");
    await answer(0, 10);
    await tap("Continuer");
    await press("Commencer");
    await press("Série terminée");
    await isKept(planned);
    await reopen(5);
    await shows("Force A");
    await press("Série terminée");
    await press("Revenir aux parties");
    await shows("Ta séance");
    expect(page().querySelector(".feel-line")).toBeNull();
    await press("Reprendre");
    await shows("Récapitulatif");
    await press("Valider la séance");
    await wait(async () => expect((await saved(planned)).isPlanned).toBe(false));
    expect(await feelings()).toEqual([{ id: planned.id, fatigue: 10, soreness: null }]);

    // They go with their session.
    await data.write(remove(sessions, planned.id));
    expect(await feelings()).toEqual([]);
  });

  it("are not asked for the plan of a day gone by", async () => {
    await lead(await plan([force()], "2026-12-23"), "Ta séance");
    expect(page().querySelector(".feel-line")).toBeNull();
  });

  it("leave nothing when the run is given up", async () => {
    const planned = await plan([force()]);
    await lead(planned, "Ton ressenti");
    await answer(0, 5);
    await tap("Continuer");
    await press("Commencer");
    await isKept(planned);
    await press("Quitter");
    await press("Quitter sans enregistrer");
    await wait(async () => expect(await data.all(sessionDrafts)).toEqual([]));
    expect(await feelings()).toEqual([]);
  });

  it("change neither what the card says nor the session that is saved", async () => {
    await lowNights();
    const through = async (answered: boolean) => {
      const planned = await plan([force()]);
      await lead(planned, "Ton ressenti");
      if (answered) {
        await answer(0, 10);
        await answer(1, 6);
      }
      await tap(answered ? "Continuer" : "Passer");
      await shows("Ta séance");
      const card = textOf(page().querySelector(".prep-fold"));
      const actions = all(".actionbar button").map(named);
      await finish(planned);
      const { rpe, durationSeconds, parts } = await saved(planned);
      const sets = parts.flatMap((part) => (part.type === "strength" ? part.sets : []));
      while (places.get().length > 1) await act(async () => back());
      return { card, actions, rpe, durationSeconds, sets: sets.map(({ reps, loadKg }) => `${reps} × ${loadKg}`) };
    };
    const without = await through(false);
    expect(without.card).toContain("VFC basse sur 7 nuits");
    expect(await through(true)).toEqual(without);
  });
});

describe("a heavy day holds the rise of a proposed Renfo (#1372)", () => {
  const BASE = "Base · 12 à 15 reps, en gardant 1 à 3 reps en réserve.";
  const row = (reps: number, kg: number | string) =>
    accessory([line("Pendlay row", [reps], [quantity("kg", kg)])], { times: 2, description: BASE });
  /** Fifteen rows at 50 kg were done; twelve at 52.5 kg are planned today. */
  async function rising(): Promise<Session> {
    const last = await plan([row(15, 50)], "2026-12-20");
    const movementId = last.parts[0]?.movements[0]?.movementId ?? "";
    const plannedSets = [0, 1].map((position) => ({
      id: newId(),
      position,
      movementId,
      reps: 15,
      loadKg: Decimal.of(50),
      pair: false,
      seconds: null,
      heldSeconds: null,
      isWarmup: false,
    }));
    await data.write(save(sessions, { ...last, isPlanned: false, plannedSets }));
    return plan([row(12, "52.5")]);
  }
  const alert = () => textOf(page().querySelector(".alert"));
  /** To « Ta séance » with these answers. */
  async function answered(planned: Session, fatigue: number | "", soreness: number | "" = "") {
    await lead(planned, "Ton ressenti");
    await answer(0, fatigue);
    await answer(1, soreness);
    await tap(fatigue === "" && soreness === "" ? "Passer" : "Continuer");
    await shows("Ta séance");
  }
  const first = () => all(".run-stepper strong").map(textOf);

  it("does the last time again, says so, and saves it as the plan", async () => {
    const planned = await rising();
    await answered(planned, 8);
    expect(alert()).toContain("Pas de hausse aujourd'hui");
    expect(alert()).toContain("Fatigue à 8 sur 10 : tu refais les reps et les charges de la dernière fois.");
    expect(alert()).toMatch(/Pendlay row : 52,5 devient {1,2}→ 50 kg, 12 devient {1,2}→ 15 reps/);
    await press("Commencer");
    expect(first()).toEqual(["15", "50"]);
    // The app is stopped, and goes on with what was held.
    await isKept(planned);
    await reopen(5);
    await shows("2× Renfo A");
    expect(first()).toEqual(["15", "50"]);
    await press("Série terminée");
    await press("Série terminée");
    await press("Valider la séance");
    await wait(async () => expect((await saved(planned)).isPlanned).toBe(false));
    const { plannedSets } = await saved(planned);
    expect(plannedSets.map(({ reps, loadKg }) => `${reps} × ${loadKg}`)).toEqual(["15 × 50", "15 × 50"]);
  });

  it("keeps the plan in one tap, and takes it back", async () => {
    const planned = await rising();
    await answered(planned, 7, 5);
    expect(alert()).toContain("Fatigue à 7 sur 10 et courbatures à 5 sur 6 :");
    await press("Garder la séance prévue");
    expect(alert()).toContain("Séance prévue gardée");
    expect(alert()).toContain("une série ratée aujourd'hui ne fera pas baisser ta charge.");
    await press("Reprendre la dernière fois");
    expect(alert()).toContain("Pas de hausse aujourd'hui");
    await press("Garder la séance prévue");
    await press("Commencer");
    expect(first()).toEqual(["12", "52,5"]);
  });

  it("changes nothing under the thresholds, without an answer, or when nothing was going up", async () => {
    const planned = await rising();
    await answered(planned, 6, 3);
    expect(page().querySelector(".alert")).toBeNull();
    await press("Modifier");
    await answer(1, 4);
    await tap("Continuer");
    expect(alert()).toContain("Courbatures à 4 sur 6 :");
    await press("Modifier");
    await answer(0, "");
    await answer(1, "");
    await press("Passer");
    expect(page().querySelector(".alert")).toBeNull();
    await press("Commencer");
    expect(first()).toEqual(["12", "52,5"]);
  });

  it("says nothing of a plan without a rise", async () => {
    await answered(await plan([rows()]), 10, 6);
    expect(page().querySelector(".alert")).toBeNull();
  });

  it("does not add up with a session lightened by the nights", async () => {
    await lowNights();
    await answered(await rising(), 9);
    expect(alert()).toContain("Pas de hausse aujourd'hui");
    await press("Alléger la séance");
    expect(page().querySelector(".alert")).toBeNull();
    await press("Commencer");
    // Lightened from the plan, not from the last time.
    expect(first()).toEqual(["12", "37,5"]);
  });
});

/** The card that the phone shows now. */
const card = () => timerPhone.shown?.cards.findLast(({ at }) => at <= Date.now());
/** A press of a button of the notification, on the card it shows unless another is given. */
const pressCard = (press: CardPressed["press"], shown = card(), at = Date.now(), id = ++timerPhone.pressed) =>
  act(async () => {
    const pressed = { run: timerPhone.shown?.run ?? "", key: shown?.key ?? "", press, at, id };
    for (const listener of timerPhone.presses) listener(pressed);
  });
/** The app goes off screen, or comes back. */
const hide = (hidden: boolean) =>
  act(async () => {
    Object.defineProperty(document, "visibilityState", {
      configurable: true,
      get: () => (hidden ? "hidden" : "visible"),
    });
    document.dispatchEvent(new Event("visibilitychange"));
  });
/** Android stops the app, its service with it or not, and it is opened again `after` seconds. */
async function stopped(after: number, service: boolean) {
  const { shown } = timerPhone;
  await act(async () => root.unmount());
  timerPhone.shown = service ? shown : null;
  vi.setSystemTime(Date.now() + after * 1000);
  logbook.set(null);
  while (places.get().length > 1) back();
  await draw();
  await act(() => followLogbook());
}

describe("with the service of the phone", () => {
  beforeEach(() => {
    timerPhone.starts = true;
  });

  for (const [name, way] of [
    [RESTORED, "/restore"],
    [IMPORTED, "/import"],
  ] as const) {
    it(`a logbook put in place from ${way} closes the run that is open, and gets nothing of it`, async () => {
      const planned = await plan([rows()]);
      // The worst case: the other logbook has the same session, still planned.
      await data.copyTo(await freePath(sqlite, name));
      await act(() => followLogbook());
      await openRun(planned);
      await press("Commencer");
      await press("Série terminée");
      expect(step()[0]).toBe("Récupère");
      await isKept(planned);
      const run = theRun.get();
      const [listener] = timerPhone.presses;
      const id = ++timerPhone.pressed;
      const waiting = { run: planned.id, key: card()?.key ?? "", press: "main", at: Date.now(), id } as const;
      expect(timerPhone.shown).not.toBeNull();

      await act(() => data.replaceWith(sqlite, name));
      expect(places.get().map(({ address }) => address)).toEqual(["/", way]);
      expect(theRun.get()).toBeNull();
      expect(sessionInProgress.get()).toBeNull();
      expect(phone.screen).toBe(false);
      await wait(() => expect(timerPhone.shown).toBeNull());
      expect(timerPhone.presses.size).toBe(0);
      const given = timerPhone.given;
      const beeps = (Object.keys(sounds) as (keyof typeof sounds)[]).map((sound) => vi.spyOn(sounds, sound));
      await goes(200); // past the rest
      // A button that the page hears of late does nothing, and is answered: the notification would wait for it.
      await act(async () => listener?.(waiting));
      expect(timerPhone.answered).toContain(id);
      run?.press("pause");
      expect(await run?.save(null)).toEqual({ problem: "gone", scores: [] });
      expect(timerPhone.given).toBe(given);
      for (const beep of beeps) {
        expect(beep).not.toHaveBeenCalled();
        beep.mockRestore();
      }
      expect(await kept(planned)).toBeNull();
      expect((await saved(planned)).isPlanned).toBe(true);
    });
  }

  it("the notification follows the run, and its buttons do what those of the screen do", async () => {
    const planned = await plan([rows()]);
    await openRun(planned);
    expect(timerPhone.shown).toBeNull();
    await press("Commencer");
    expect(card()?.title).toBe("Pendlay row · série 1 sur 2");
    await pressCard("main");
    expect(step()[0]).toBe("Récupère");
    expect(card()?.buttons.map(({ text }) => text)).toEqual(["Pause", "+ 15 s", "Passer"]);
    await pressCard("more");
    expect(timer()).toBe("2:15");
    await pressCard("pause");
    await goes(600);
    expect(timer()).toBe("2:15");
    expect(card()?.title).toBe("En pause · reste 2:15");
    await pressCard("pause");
    await goes(5);
    expect(timer()).toBe("2:10");
    expect(card()?.clock?.to).toBe(Date.now() + 130_000);
  });

  it("a button pressed on a card that is no longer that of the run does nothing", async () => {
    await openRun(await plan([rows()]));
    await press("Commencer");
    const set = card();
    await pressCard("main");
    await pressCard("main", set);
    expect(step()[0]).toBe("Récupère");
    // Pressed as the rest had 1 s left, and told once the row was there: it is that rest that is paused.
    await goes(119);
    const [rest, pressedAt] = [card(), Date.now()];
    vi.setSystemTime(Date.now() + 3_000);
    await pressCard("pause", rest, pressedAt);
    expect(timer()).toBe("0:01");
    expect(card()?.title).toBe("En pause · reste 0:01");
  });

  it("a pause told once its rest is over is still a pause, and each press is done once", async () => {
    await openRun(await plan([rows()]));
    await press("Commencer");
    await press("Série terminée");
    await hide(true);
    // Its page is frozen: it hears of nothing for 10 min, then finds the time first, and the presses after.
    const rest = card();
    const pressedAt = Date.now() + 60_000;
    vi.setSystemTime(Date.now() + 600_000);
    await hide(false);
    expect(step()[1]).toBe("Pendlay row");
    const id = ++timerPhone.pressed;
    await pressCard("more", rest, pressedAt, id);
    await pressCard("more", rest, pressedAt, id);
    await pressCard("pause", rest, pressedAt + 1_000);
    expect(timer()).toBe("1:14");
    expect(card()?.title).toBe("En pause · reste 1:14");
    expect(timerPhone.answered.slice(-3)).toEqual([id, id, id + 1]);
  });

  it("a page that is woken with the phone locked is not on screen", () => {
    vi.stubGlobal("ChalkerScreen", { isInFront: () => false });
    expect(document.visibilityState).toBe("visible");
    expect(isOnScreen()).toBe(false);
    vi.unstubAllGlobals();
    expect(isOnScreen()).toBe(true);
  });

  it("the app that wakes up is where its phone is, and says nothing", async () => {
    await openRun(await plan([superset()]));
    await press("Commencer");
    await press("Série terminée");
    await press("Lancer le chrono");
    await hide(true);
    // 3 s to get ready, 30 s of plank, and 20 s of the rest.
    vi.setSystemTime(Date.now() + 53_000);
    await hide(false);
    expect(step()[0]).toBe("Récupère");
    expect(timer()).toBe("1:10");
    expect(all(".alert")).toHaveLength(0);
  });

  it("the app swiped away while its phone goes on opens at the same place; stopped with it, it says so", async () => {
    await openRun(await plan([superset()]));
    await press("Commencer");
    await press("Série terminée");
    await press("Lancer le chrono");
    await stopped(53, true);
    await wait(() => expect(step()[0]).toBe("Récupère"));
    expect(timer()).toBe("1:10");
    expect(all(".alert")).toHaveLength(0);
    await stopped(200, false);
    await wait(() => expect(all(".alert")).toHaveLength(1));
    // It goes on from there with a service of its own.
    expect(timerPhone.shown).not.toBeNull();
  });

  it("no notification outlives its run", async () => {
    const left = await plan([rows()]);
    await openRun(left);
    await press("Commencer");
    expect(timerPhone.shown?.run).toBe(left.id);
    await act(async () => back());
    await tap("Quitter sans enregistrer");
    await wait(() => expect(timerPhone.shown).toBeNull());

    const done = await plan([force()]);
    await toRecap(done);
    expect(card()).toMatchObject({ title: "Séance à valider", isOngoing: false, buttons: [] });
    await press("Valider la séance");
    await wait(async () => expect((await saved(done)).isPlanned).toBe(false));
    await wait(() => expect(timerPhone.shown).toBeNull());

    // Its service was left by a run that is not opened again.
    timerPhone.shown = { run: "gone", again: false, cards: [], rings: [] };
    await act(() => followLogbook());
    expect(timerPhone.shown).toBeNull();
  });

  it("the notifications are explained once, before the run begins, and both answers begin it", async () => {
    Object.assign(timerPhone, { allowed: false, toAsk: true });
    await openRun(await plan([force(), rows()]));
    await press("Commencer");
    expect(title()).toBe("Suis ta séance sans rouvrir Chalker");
    // Back is not an answer.
    await act(async () => back());
    await shows("Ta séance");
    await press("Commencer");
    await press("Activer les notifications");
    await shows("Force A");
    expect(timerPhone).toMatchObject({ asked: 1, allowed: true });
    expect(card()?.title).toBe("Back squat · série 1 sur 2");
  });

  it("without the notifications the run works, « Ta séance » says it, and turning them on shows the run", async () => {
    Object.assign(timerPhone, { allowed: false, toAsk: true, answers: false });
    await openRun(await plan([rows()]));
    await press("Commencer");
    await press("Continuer sans notification");
    await shows("2× Renfo A");
    expect(timerPhone.asked).toBe(0);
    await press("Série terminée");
    await goes(120);
    await press("Série terminée");
    await press("Revenir aux parties");
    await says("Les notifications sont désactivées");
    await press("Activer les notifications");
    await says("Les notifications sont désactivées");
    timerPhone.answers = true;
    const { given } = timerPhone;
    await press("Activer les notifications");
    await wait(() => expect(textOf(page())).not.toContain("Les notifications sont désactivées"));
    expect(timerPhone.given).toBe(given + 1);
    expect(timerPhone.shown?.again).toBe(true);
  });
});

it("the reps in reserve are asked on the rest and on the summary, kept by a closed app and saved", async () => {
  const description = planTexts("Plan.Part.Reps", "12", "15");
  const planned = await plan([
    accessory([line("Bench press", [12], [quantity("kg", 60)])], { description }),
    accessory([line("Pendlay row", [12], [quantity("kg", 50)])], { description }),
  ]);
  const numbers = () => all(".feel input") as HTMLInputElement[];
  const answer = async (reserve: number) => act(async () => numbers()[reserve]?.click());
  const checked = () => numbers().findIndex((input) => input.checked);
  const legend = () => textOf(page().querySelector(".feel legend"));
  await openRun(planned);
  await press("Commencer");
  expect(numbers()).toHaveLength(0);
  await press("Série terminée");
  expect(legend()).toBe("Combien de reps aurais-tu encore pu faire ? (facultatif)");
  await answer(3);
  expect(checked()).toBe(3);
  await answer(3);
  expect(checked()).toBe(-1);
  await answer(0);
  await isKept(planned);

  // The app is closed, then opened again.
  await act(async () => root.unmount());
  while (places.get().length > 1) back();
  await draw();
  await lead(planned, "Renfo A");
  expect(checked()).toBe(0);

  await press("Passer le repos");
  await press("Passer le repos");
  await press("Série terminée");
  await shows("Récapitulatif");
  expect(legend()).toBe("Pendlay row : combien de reps en plus ? (facultatif)");
  await press("Valider la séance");
  await wait(async () => expect((await saved(planned)).isPlanned).toBe(false));
  const sets = (await saved(planned)).plannedSets;
  expect(sets.map((s) => s.repsInReserve)).toEqual([0, undefined]);
});
