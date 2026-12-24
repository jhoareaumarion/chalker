// @vitest-environment happy-dom
import { act } from "react";
import { createRoot, type Root } from "react-dom/client";
import { afterEach, beforeEach, expect, it, vi } from "vitest";
import { App } from "../../src/App";
import { catalogues } from "../../src/catalogues";
import { NEW_SESSION, readDraft } from "../../src/data/sessionDrafts";
import { back, open, places } from "../../src/navigation";
import { newAthlete } from "../../src/rules/athlete";
import type { AmrapPart, EmomPart, ForTimePart, SessionPart } from "../../src/rules/session";
import { newStepsLine, newStepsPart } from "../../src/rules/steps-rules";
import { ENTRY, openFilledEntry } from "../../src/screens/entry/openEntry";
import { Database, save } from "../../src/storage/database";
import { openFile } from "../../src/storage/open";
import { athletes, records, sessions } from "../../src/storage/tables";
import { nodeSqlite } from "../storage/node";

// The scenarios of the site (tests/Chalker.E2E.Tests/StepsTests.cs), on the pages of the app and a real database: the
// same answers are refused with the same words, and the same session is saved.

const storage = vi.hoisted((): { data: Promise<unknown> } => ({ data: Promise.resolve() }));
vi.mock("../../src/storage/storage", () => ({ database: () => storage.data }));

let data: Database;
let root: Root;

const page = () => document.querySelector("#contenu") as HTMLElement;
const all = (selector: string) => [...page().querySelectorAll<HTMLElement>(selector)];
const textOf = (element: Element | null | undefined) =>
  element?.textContent
    ?.replaceAll(/[\u00a0\u202f]/g, " ")
    .replaceAll("’", "'")
    .replaceAll("\u2011", "-")
    .trim() ?? "";
const texts = (selector: string) => all(selector).map(textOf);
const title = () => textOf(page().querySelector("h1"));
const eyebrow = () => textOf(page().querySelector(".eyebrow"));
const shows = (expected: string) => act(() => vi.waitFor(() => expect(title()).toBe(expected), 4_000));

async function click(element: HTMLElement | undefined, name: string) {
  if (!element) throw new Error(`« ${name} » is not on « ${title()} »: ${textOf(page())}`);
  await act(async () => element.click());
}
const press = (name: string) =>
  click(
    all("button").find((b) => textOf(b) === name || b.getAttribute("aria-label") === name),
    name,
  );
const pick = (name: string) =>
  click(
    all("a.pick").find((a) => textOf(a.querySelector(".pick-name")) === name),
    name,
  );
const link = (name: string) =>
  click(
    all("a").find((a) => textOf(a) === name || textOf(a.querySelector(".row-title")) === name),
    name,
  );
/** The field of this label, in its nth occurrence. */
function field(label: string, at = 0) {
  const named = [
    ...all("label")
      .filter((l) => textOf(l).startsWith(label))
      .map((l) => (l as HTMLLabelElement).control),
    ...all("input, textarea").filter((i) => i.getAttribute("aria-label")?.startsWith(label)),
  ][at];
  if (!named) throw new Error(`No field « ${label} » on « ${title()} »: ${textOf(page())}`);
  return named as HTMLInputElement;
}
async function type(label: string, value: string, at = 0) {
  const input = field(label, at);
  const own = Object.getOwnPropertyDescriptor(Object.getPrototypeOf(input), "value");
  await act(async () => {
    own?.set?.call(input, value);
    input.dispatchEvent(new Event("input", { bubbles: true }));
  });
}
const tick = (label: string, at = 0) => click(field(label, at), label);
/** Enter, in a field: the main button of the page. */
const next = async (name = "Continuer") => {
  const button = all("button[type=submit]")[0];
  expect(textOf(button)).toBe(name);
  await click(button, name);
};
const error = () => texts(".error-msg, .alert-error");

async function movement(name: string, figures?: () => Promise<void>) {
  await pick(name);
  await shows(name);
  await figures?.();
  await next("Ajouter");
}

async function start() {
  await act(async () => open(ENTRY));
  await shows("Par quoi ça commence ?");
}

async function onlySession() {
  await act(() => vi.waitFor(async () => expect(await data.all(sessions)).toHaveLength(1), 4_000));
  const [session] = await data.all(sessions);
  if (!session) throw new Error("Nothing saved");
  expect(places.get().map(({ address }) => address)).toEqual(["/", `/sessions/${session.id}`]);
  expect(await readDraft(data, NEW_SESSION)).toBeNull();
  return { session, part: session.parts[0] as SessionPart };
}

async function draw() {
  document.body.innerHTML = "<div></div>";
  root = createRoot(document.querySelector("div") as HTMLElement);
  await act(async () => root.render(<App />));
}

async function close() {
  await act(async () => root.unmount());
  while (places.get().length > 1) back();
}

/** The app is killed, then opened again on the same data. */
async function kill() {
  await close();
  await draw();
}

const draft = async () => JSON.parse((await readDraft(data, NEW_SESSION)) ?? "null");

beforeEach(async () => {
  Object.assign(globalThis, { IS_REACT_ACT_ENVIRONMENT: true });
  vi.useFakeTimers({ toFake: ["Date"], now: new Date("2026-12-24T17:30:00Z") });
  window.scrollTo = () => {};
  data = new Database(await openFile(nodeSqlite()));
  await data.addSeed(catalogues.movements, catalogues.aliases, new Date().toISOString());
  await data.write(save(athletes, newAthlete()));
  storage.data = Promise.resolve(data);
  await draw();
});

afterEach(async () => {
  await close();
  vi.useRealTimers();
  await data.close();
});

it("an AMRAP is entered step by step, and going back loses nothing", async () => {
  await start();
  await pick("AMRAP");
  await shows("Quelle durée ?");
  expect(page().querySelector("[role=spinbutton]")?.getAttribute("aria-valuenow")).toBe("12");

  // A refused value is said on its own page.
  await type("Nombre de fois", "11");
  await next();
  await shows("Quelle durée ?");
  expect(error()).toEqual(["Le nombre de fois va de 1 à 10."]);
  await type("Nombre de fois", "1");
  await press("Une fois de plus");
  await next();

  // A search without accents, by another name; the figures are asked at once, only those that the movement takes.
  await shows("Quels mouvements ?");
  await type("Rechercher un mouvement", "tractión");
  await vi.waitFor(() => expect(texts("a.pick .pick-name")).toContain("Pull-up"));
  expect(texts("a.pick .pick-name")).not.toContain("Burpee");
  await type("Rechercher un mouvement", "");
  await movement("American kettlebell swing", async () => {
    await type("Reps", "0");
    await next("Ajouter");
    expect(error()).toEqual(["Indique de 1 à 999 reps."]);
    await tick("15");
    expect(field("Reps").value).toBe("15");
    await tick("24");
    await tick("×2, une charge par main");
  });
  expect(texts(".pick-note").slice(0, 1)).toEqual(["15 reps · 24 kg ×2"]);
  await movement("Row erg");
  await movement("Burpee");
  await next2("Continuer");

  await shows("Que fait-on dans un tour ?");
  expect(texts(".mv-item .row-title")).toEqual(["American kettlebell swing", "Row erg", "Burpee"]);
  expect(texts(".mv-sum")).toEqual(["15 reps · 24 kg ×2", "10 cal", "10 reps"]);
  await click(
    all(".mv-item:nth-child(3) button").find((b) => textOf(b) === "Monter"),
    "Monter",
  );
  expect(texts(".mv-item .row-title")).toEqual(["American kettlebell swing", "Burpee", "Row erg"]);
  // Correcting a line comes back to the list.
  await link("Row erg");
  await shows("Row erg");
  await type("Calories", "20", 1);
  await next("Enregistrer");
  expect(texts(".mv-sum")[2]).toBe("20 cal");

  await act(async () => back());
  await shows("Quels mouvements ?");
  await act(async () => back());
  await shows("Quelle durée ?");
  expect(field("Nombre de fois").value).toBe("2");
  await next();
  await shows("Que fait-on dans un tour ?");
  await next();

  await shows("Une autre partie ?");
  expect(eyebrow()).toBe("WOD libre · 1 partie");
  expect(texts(".part-kind")).toEqual(["2× AMRAP 12′"]);
  expect(texts(".tile-scheme")).toEqual(["15 · 24 kg ×2", "10", "20 cal"]);
  await next();

  await shows("Date et score");
  expect(eyebrow()).toBe("WOD libre · 2× AMRAP 12′");
  await next();
  expect(error()).toEqual(["Indique au moins un tour complet ou une rep."]);
  await type("Tours complets", "5");
  await type("American kettlebell swing", "16");
  await next();
  expect(error()).toEqual(["American kettlebell swing : un nombre entier de 0 à 15."]);
  await type("American kettlebell swing", "12");
  expect(textOf(page().querySelector("output"))).toBe("5t + 12");
  await next();

  await shows("Comment était ta séance, dans son ensemble ?");
  await click(all("input[type=radio]")[6], "7");
  await next();
  await shows("Ta séance");
  expect(texts(".session-head strong")).toEqual(["5t + 12"]);
  expect(textOf(page())).toContain("Assez difficile");
  expect(textOf(page())).toContain("Jeu. 24 déc. 2026, 18:30");
  await type("Notes", "Au parc");
  await press("Enregistrer la séance");

  const { session, part } = await onlySession();
  const amrap = part as AmrapPart;
  expect([session.isPlanned, session.rpe, session.notes]).toEqual([false, 7, "Au parc"]);
  expect([amrap.durationSeconds, amrap.times, amrap.rounds, amrap.extraReps]).toEqual([720, 2, 5, 12]);
  expect(amrap.lastRoundReps).toEqual([12, 0, 0]);
  expect(amrap.movements.map((line) => line.reps)).toEqual([15, 10, null]);
  expect(amrap.movements.map((l) => l.quantities.map((q) => [q.unit, q.value.toString(), q.pair]))).toEqual([
    [["kg", "24", true]],
    [],
    [["cal", "20", false]],
  ]);

  // Saved, it is no draft any more.
  await start();
  expect(textOf(page())).not.toContain("Saisie reprise");
});

/** « Continuer » where it submits nothing: the page of the movements. */
const next2 = press;

it("an EMOM has a total, movements with their duration and one score", async () => {
  await start();
  await pick("EMOM");
  await shows("Quelle durée ?");
  await tick("12");
  await next();
  await movement("American kettlebell swing", () => tick("24"));
  expect(texts(".pick-note").slice(0, 1)).toEqual(["1:00 · 24 kg"]);
  await movement("Row erg");
  await movement("Burpee", () => tick("0:30"));
  await press("Continuer");

  // A minute that is not filled is said, then corrected.
  await shows("Que fait-on à chaque minute ?");
  await next();
  expect(error()).toEqual(["Burpee fait 30 s. Les mouvements qui partagent une minute doivent faire 60 s en tout."]);
  await act(async () => back());
  await shows("Quels mouvements ?");
  await movement("Pull-up", () => tick("0:30"));
  await press("Continuer");
  expect(texts(".mv-sum")).toEqual(["1:00 · 24 kg", "1:00", "0:30", "0:30"]);
  expect(textOf(page())).toContain("Un passage de 3:00");
  expect(textOf(page().querySelector("output"))).toBe("4 fois");
  await next();
  expect(texts(".part-kind")).toEqual(["EMOM 12′"]);
  await next();
  await shows("Date et score");
  await next();
  expect(error()).toEqual(["Indique ton résultat, en reps."]);
  await type("Reps et calories en tout", "130");
  await next();
  await next();
  await shows("Ta séance");
  expect(texts(".session-head strong")).toEqual(["130 reps"]);
  await press("Enregistrer la séance");

  const emom = (await onlySession()).part as EmomPart;
  expect([emom.intervalSeconds * emom.intervalCount, emom.totalReps]).toEqual([720, 130]);
  expect(emom.movements.map((line) => line.intervalSeconds)).toEqual([60, 60, 30, 30]);
  expect(emom.movements.map((line) => line.reps)).toEqual([null, null, null, null]);
});

it("a buy-in comes before a movement in max reps, and the score is a number of reps", async () => {
  await start();
  await pick("AMRAP");
  await tick("Commencer par un buy-in");
  await next();
  await shows("Quel buy-in ?");
  await next();
  expect(error()).toHaveLength(1);
  await press("Ajouter un mouvement");
  await movement("Row erg", () => tick("15"));
  await press("Continuer");
  await shows("Quel buy-in ?");
  await next();
  await shows("Quels mouvements ?");
  await movement("Burpee", async () => {
    await tick("Max reps");
    expect(textOf(page())).toContain("Autant de reps que possible dans le temps qui reste après le buy-in.");
  });
  await press("Continuer");
  await shows("Que fait-on dans un tour ?");
  expect(texts(".mv-sum")).toEqual(["Max reps"]);
  await next();
  await next();
  await shows("Date et score");
  await type("Reps en tout", "87");
  await next();
  await press("Passer");
  await shows("Ta séance");
  expect(texts(".tile-scheme")).toEqual(["Buy-in 15 cal", "Max reps"]);
  expect(texts(".session-head strong")).toEqual(["87 reps"]);
  await press("Enregistrer la séance");
  const amrap = (await onlySession()).part as AmrapPart;
  expect([amrap.rounds, amrap.extraReps]).toEqual([0, 87]);
  expect(amrap.movements.map((line) => line.isBuyIn)).toEqual([true, false]);
});

it("a WOD to come asks neither a score nor the RPE, and is planned", async () => {
  await start();
  await pick("AMRAP");
  await next();
  await movement("Burpee");
  await press("Continuer");
  await next();
  await next();
  await type("Tours complets", "5");
  await type("Date", "2026-12-26T18:00");
  await shows("Quelle date ?");
  await next();
  await shows("Ta séance");
  expect(textOf(page())).not.toContain("RPE");
  await press("Planifier");
  const { session, part } = await onlySession();
  expect([session.isPlanned, session.rpe, (part as AmrapPart).rounds]).toEqual([true, null, null]);
});

it("a For Time in two blocks, stopped by its cap, says what was missing", async () => {
  await start();
  await pick("For Time");
  await shows("Quel time cap ?");
  await tick("15");
  await next();
  await shows("Que fait-on dans un round ?");
  await type("Nombre de rounds", "3");
  await press("Ajouter un mouvement");
  await movement("Thruster", () => type("Charge", "52,5"));
  await press("Continuer");
  await press("Ajouter un autre bloc");
  await shows("Que fait-on dans un round ?");
  expect(eyebrow()).toBe("WOD libre · Partie 1 · For Time · Bloc 2");
  expect(texts(".row-title")).toEqual(["Bloc 1 · 3 rounds"]);
  await press("Ajouter un mouvement");
  await movement("Box jump");
  await press("Continuer");
  await next();
  await shows("Une autre partie ?");
  await next();
  await tick("Cap atteint");
  await type("Reps manquantes", "12");
  await next();
  await press("Passer");
  await press("Enregistrer la séance");
  const part = (await onlySession()).part as ForTimePart;
  expect(part.movements[0]?.quantities.map((q) => q.value.toString())).toEqual(["52.5"]);
  expect(part.repsMissing).toBe(12);
});

it.each(["52,5", "52.5"])("a load typed %s is 52.5 kg, never 525, and no line of a WOD is a record", async (typed) => {
  await start();
  await pick("For Time");
  await press("Pas de time cap");
  await press("Ajouter un mouvement");
  await movement("Back squat", async () => {
    await type("Reps", "5");
    await type("Charge", typed);
  });
  await press("Continuer");
  await next();
  await next();
  await type("Temps", "5:30");
  await next();
  await press("Passer");
  await press("Enregistrer la séance");
  const { part } = await onlySession();
  expect((part as ForTimePart).movements[0]?.quantities[0]?.value.toString()).toBe("52.5");
  expect(await data.all(records)).toEqual([]);
});

it("the app killed in the middle of a page, all that was typed is there again", async () => {
  await start();
  await pick("AMRAP");
  await next();
  await movement("Burpee");
  await pick("Wall ball");
  await shows("Wall ball");
  await type("Reps", "37");
  // Without the end of a page: Android ends the process.
  await vi.waitFor(async () => expect((await draft()).typed.line.n).toBe("37"), 5_000);
  await kill();
  await act(async () => open(ENTRY));
  await shows("Wall ball");
  expect(textOf(page())).toContain("Saisie reprise");
  expect(field("Reps").value).toBe("37");
  await next("Ajouter");
  expect(texts(".pick-note").slice(0, 2)).toEqual(["10 reps", expect.stringContaining("37 reps")]);

  // Erased, it begins again.
  await kill();
  await act(async () => open(ENTRY));
  await shows("Quels mouvements ?");
  await press("Effacer");
  await shows("Par quoi ça commence ?");
  await vi.waitFor(async () => expect(await draft()).toBeNull());
});

it("a page left with back leaves its draft, and an entry opened and left leaves none", async () => {
  await start();
  await act(async () => back());
  expect(places.get()).toHaveLength(1);
  expect(await draft()).toBeNull();

  await start();
  await pick("AMRAP");
  await act(async () => back());
  await shows("Par quoi ça commence ?");
  await act(async () => back());
  expect(places.get()).toHaveLength(1);
  await vi.waitFor(async () => expect((await draft())?.parts[0]?.type).toBe("amrap"));
});

it("an entry opened with its parts begins at its score, and never takes the place of another one", async () => {
  const burpee = [...(await data.movements()).values()].find((m) => m.name === "Burpee");
  if (!burpee) throw new Error("No burpee");
  const base = { ...newStepsPart("for_time"), withCap: false };
  const part = {
    ...base,
    blocks: [
      {
        rounds: "1",
        lift: null,
        lines: [
          {
            ...newStepsLine(
              base,
              { id: burpee.id, name: "Burpee", defaultUnit: null, implements: null, isRest: false },
              "",
              "",
            ),
            n: "100",
          },
        ],
      },
    ],
  };
  await start();
  await pick("AMRAP");
  await act(async () => back());
  await act(async () => back());

  await act(async () => openFilledEntry([part], "Benchmark · Made up · Rx"));
  await shows("Benchmark · Made up · Rx");
  expect(textOf(page())).toContain("Tu as une séance commencée");
  await press("L'effacer et continuer");
  await shows("Date et score");
  expect(eyebrow()).toBe("Benchmark · Made up · Rx");
  await type("Temps", "9:05");
  await next();
  await press("Passer");
  await press("Enregistrer la séance");
  expect(((await onlySession()).part as ForTimePart).timeSeconds).toBe(545);
});
