// @vitest-environment happy-dom
import { act } from "react";
import { createRoot, type Root } from "react-dom/client";
import { afterEach, beforeEach, expect, it, vi } from "vitest";
import { App } from "../../src/App";
import { catalogues } from "../../src/catalogues";
import { readDraft } from "../../src/data/sessionDrafts";
import { allMovements } from "../../src/data/shared";
import { back, followLinks, open, places } from "../../src/navigation";
import { newAthlete } from "../../src/rules/athlete";
import { Decimal } from "../../src/rules/decimal";
import { newSessionRecord } from "../../src/rules/new-session";
import type { RepMaxRecord } from "../../src/rules/rep-max-record";
import type { Session, SessionPart } from "../../src/rules/session";
import { newPartForm, newQuantityForm, newSetForm, type PartForm } from "../../src/rules/session-form";
import type { Workout } from "../../src/rules/workout";
import { markPart } from "../../src/screens/benchmarks/markPart";
import { Database, remove, save } from "../../src/storage/database";
import { newId } from "../../src/storage/ids";
import { openFile } from "../../src/storage/open";
import { athletes, records, sessionDrafts, sessions, workouts } from "../../src/storage/tables";
import { common } from "../../src/texts/texts";
import { nodeSqlite } from "../storage/node";

// Correcting and deleting a session, on the pages of the app and a real database.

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
    .trim() ?? "";
const title = () => textOf(page().querySelector("h1"));
const shows = (expected: string) => act(() => vi.waitFor(() => expect(title()).toBe(expected), 4_000));
const says = (expected: string) => act(() => vi.waitFor(() => expect(textOf(page())).toContain(expected), 4_000));

async function click(element: HTMLElement | undefined, name: string) {
  if (!element) throw new Error(`« ${name} » is not on « ${title()} »: ${textOf(page())}`);
  await act(async () => element.click());
}
const named = (element: Element) => element.getAttribute("aria-label") ?? textOf(element);
const press = (name: string) =>
  click(
    all("button").find((b) => named(b) === name),
    name,
  );
const link = (name: string) =>
  click(
    all("a").find((a) => named(a) === name || textOf(a.querySelector(".row-title")) === name),
    name,
  );
function field(label: string) {
  const found =
    (all("label").find((l) => textOf(l).startsWith(label)) as HTMLLabelElement | undefined)?.control ??
    all("input, textarea").find((i) => i.getAttribute("aria-label")?.startsWith(label));
  if (!found) throw new Error(`No field « ${label} » on « ${title()} »: ${textOf(page())}`);
  return found as HTMLInputElement;
}
async function type(label: string, value: string) {
  const input = field(label);
  const own = Object.getOwnPropertyDescriptor(Object.getPrototypeOf(input), "value");
  await act(async () => {
    own?.set?.call(input, value);
    input.dispatchEvent(new Event("input", { bubbles: true }));
  });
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

followLinks();

beforeEach(async () => {
  Object.assign(globalThis, { IS_REACT_ACT_ENVIRONMENT: true });
  vi.useFakeTimers({ toFake: ["Date"], now: new Date("2026-12-24T18:30:00") });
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

const id = async (name: string) => {
  const found = [...(await allMovements(data)).values()].find((movement) => movement.name === name);
  if (!found) throw new Error(`No movement ${name}`);
  return found.id;
};

/** A session made as the long form of the site could: a Force part done three times, a Renfo in words, a box of 55 cm. */
async function awkward(performed = "2026-12-20T10:00", more: PartForm[] = []): Promise<Session> {
  const parts: PartForm[] = [
    newPartForm({
      type: "strength",
      times: "3",
      forceCapMin: "12",
      lifts: [await id("Back squat")],
      sets: [newSetForm({ reps: "5", load: "100" })],
    }),
    newPartForm({ type: "accessory", description: "Gainage, comme d'habitude" }),
    newPartForm({
      type: "amrap",
      durationMin: "8",
      ...(performed < "2026-12-25" && { rounds: "5", lastRoundState: "full" as const }),
      movements: [await id("Box jump")],
      reps: ["10"],
      qty: [newQuantityForm(0, { unit: "cm", value: "55", original: "55" })],
    }),
    ...more,
  ];
  const { recorded, errors } = newSessionRecord(
    { performed, notes: "Avant", rpe: 6, parts },
    {
      movements: await allMovements(data),
      catalogue: catalogues.movements,
      benchmarks: catalogues.benchmarks,
      athlete: newAthlete(),
      athleteId: "athlete",
      records: [],
    },
    "2026-12-20T09:00:00.000Z",
    "2026-12-24T18:30:00",
    newId,
  );
  if (!recorded) throw new Error(JSON.stringify(errors));
  await data.write(save(sessions, recorded.session), ...recorded.added.map((record) => save(records, record)));
  return recorded.session;
}

const saved = async (session: Session) => (await data.find(sessions, session.id)) as Session;
const changed = (session: Session) =>
  act(() => vi.waitFor(async () => expect((await saved(session)).updatedAt).not.toBe(session.updatedAt), 4_000));

/** What a part holds, without the ids that saving gives again. */
const held = (part: SessionPart) =>
  JSON.parse(
    JSON.stringify(part, (key, value) =>
      key === "id" ? undefined : typeof value === "bigint" ? String(value) : value,
    ),
  );

async function correct(session: Session) {
  await act(async () => open(`/sessions/${session.id}`));
  await act(() => vi.waitFor(() => expect(all("a[aria-label=Modifier]")).toHaveLength(1), 4_000));
  await link("Modifier");
  await says("Modification en cours");
}

it("a correction that touches no part keeps each of them as it was, the values no step holds too", async () => {
  const session = await awkward();
  await correct(session);
  await type("Notes", "Après");
  await press("Enregistrer");
  await changed(session);
  const after = await saved(session);
  expect(after.notes).toBe("Après");
  expect(after.parts.map(held)).toEqual(session.parts.map(held));
  expect(places.get().map(({ address }) => address)).toEqual(["/", `/sessions/${session.id}`]);
  expect(await readDraft(data, session.id)).toBeNull();
});

it("a score alone changed leaves the other parts as they were", async () => {
  const session = await awkward();
  await correct(session);
  await link("Date, scores, RPE et durée");
  await says("Tours complets");
  await type("Tours complets", "7");
  await press("OK");
  await says("modifié");
  await press("Enregistrer");
  await changed(session);
  const after = await saved(session);
  expect(after.parts.map(held)).toEqual([
    held(session.parts[0] as SessionPart),
    held(session.parts[1] as SessionPart),
    { ...held(session.parts[2] as SessionPart), rounds: 7 },
  ]);
});

it("a correction left and taken up again still keeps them", async () => {
  const session = await awkward();
  await correct(session);
  await type("Notes", "Plus tard");
  await act(() => vi.waitFor(async () => expect(await readDraft(data, session.id)).toContain("Plus tard"), 4_000));
  await close();
  await draw();
  await correct(session);
  expect(field("Notes").value).toBe("Plus tard");
  expect(textOf(page())).toContain("Saisie reprise");
  await press("Enregistrer");
  await changed(session);
  expect((await saved(session)).parts.map(held)).toEqual(session.parts.map(held));
});

it("leaving a changed correction asks first, and forgets it", async () => {
  const session = await awkward();
  await correct(session);
  await type("Notes", "Non");
  await act(async () => back());
  expect(textOf(document.querySelector("dialog"))).toContain("Abandonner tes modifications ?");
  await click(
    [...document.querySelectorAll<HTMLElement>("dialog button")].find((b) => textOf(b) === "OK"),
    "OK",
  );
  await act(() => vi.waitFor(() => expect(places.get().at(-1)?.address).toBe(`/sessions/${session.id}`), 4_000));
  expect(await readDraft(data, session.id)).toBeNull();
  expect((await saved(session)).notes).toBe("Avant");
});

it("a session changed while its correction is open says so before it is replaced", async () => {
  const session = await awkward();
  await correct(session);
  await type("Notes", "La mienne");
  await act(() => data.write(save(sessions, { ...session, notes: "L'autre", updatedAt: "2026-12-24T17:00:00.000Z" })));
  await press("Enregistrer");
  await says("Modifié entre-temps.");
  expect((await saved(session)).notes).toBe("L'autre");
  await press("Enregistrer");
  await act(() => vi.waitFor(async () => expect((await saved(session)).notes).toBe("La mienne"), 4_000));
});

/** A record written beside the pages: by hand without a session, else one more of that session. */
const byHand = async (sessionId: string | null = null) => {
  const at = "2026-01-02T10:00:00.000Z";
  const record: RepMaxRecord = {
    id: newId(),
    movementId: await id("Deadlift"),
    sessionId,
    reps: 1,
    loadKg: Decimal.of("140"),
    performedOn: "2026-01-02",
    note: null,
    notifiedAt: null,
    createdAt: at,
    updatedAt: at,
  };
  await data.write(save(records, record));
  return record.id;
};

const asksToDelete = async (session: Session) => {
  await act(async () => open(`/sessions/${session.id}`));
  await act(() => vi.waitFor(() => expect(all("a[aria-label=Supprimer]")).toHaveLength(1), 4_000));
  await link("Supprimer");
  await shows("Supprimer cette séance ?");
};
const deleted = async () => {
  await press("Supprimer");
  await act(() => vi.waitFor(async () => expect(await data.all(sessions)).toHaveLength(0), 4_000));
  return (await data.all(records)).map((record) => record.id);
};

it("deleting asks first, says how many PRs go with the session, and takes those only", async () => {
  const kept = await byHand();
  const session = await awkward();
  await byHand(session.id);
  const made = (await data.all(records, "session_id = ?", session.id)).length;
  expect(made).toBe(2);
  await asksToDelete(session);
  expect(textOf(page())).toContain("3 parties");
  expect(textOf(page())).toContain(`Les ${made} PR enregistrés avec cette séance seront supprimés aussi.`);
  expect(textOf(page())).not.toContain("Tes PRs ne changent pas.");
  expect(await data.all(sessions)).toHaveLength(1);
  expect(await deleted()).toEqual([kept]);
  expect(places.get().map(({ address }) => address)).toEqual(["/", "/sessions"]);
});

it("a single PR of the session is said in the singular", async () => {
  const session = await awkward();
  expect(await data.all(records, "session_id = ?", session.id)).toHaveLength(1);
  await asksToDelete(session);
  expect(textOf(page())).toContain("Le PR enregistré avec cette séance sera supprimé aussi.");
  expect(await deleted()).toEqual([]);
});

it("deleting a session without a PR says that they do not change, and they do not", async () => {
  const kept = await byHand();
  const session = await awkward();
  const made = await data.all(records, "session_id = ?", session.id);
  await data.write(...made.map((record) => remove(records, record.id)));
  await asksToDelete(session);
  expect(textOf(page())).toContain("Tes PRs ne changent pas.");
  expect(textOf(page())).not.toContain("supprimé");
  expect(await deleted()).toEqual([kept]);
});

it("the effort and the duration are given in one page each", async () => {
  const session = await awkward("2026-12-24T10:00");
  await data.write(save(sessions, { ...session, rpe: null }));
  await act(async () => open("/sessions"));
  await act(() => vi.waitFor(() => expect(all("a.rpe-ask-chip")).toHaveLength(1), 4_000));
  await click(all("a.rpe-ask-chip")[0], "RPE");
  await shows("Noter l'effort");
  await click(
    all("input[type=radio]").find((input) => (input as HTMLInputElement).value === "8"),
    "8",
  );
  await press("Ajouter la durée");
  await shows("Durée de la séance");
  await click(
    all("label").find((label) => textOf(label) === "45"),
    "45",
  );
  await press("Enregistrer la durée");
  await shows("Noter l'effort");
  await says("45 min");
  await press("Enregistrer");
  await act(() => vi.waitFor(async () => expect((await saved(session)).rpe).toBe(8), 4_000));
  expect(await saved(session)).toMatchObject({ durationSeconds: 2700, durationSource: "typed" });
});

it("a plan whose day has come is validated on its date and its score, then its effort", async () => {
  const plan = await awkward("2026-12-30T10:00");
  expect(plan.isPlanned).toBe(true);
  const due = { ...plan, performedOn: "2026-12-24" as const };
  await data.write(save(sessions, due));
  await act(async () => open(`/sessions/${plan.id}`));
  await says("Valider");
  await link("Valider");
  await shows("Date et score");
  await type("Tours complets", "4");
  await press("Continuer");
  await says("Enregistrer sans RPE");
  await press("Enregistrer sans RPE");
  await act(() => vi.waitFor(async () => expect((await saved(plan)).isPlanned).toBe(false), 4_000));
  const after = await saved(plan);
  expect(after.rpe).toBeNull();
  expect(held(after.parts[1] as SessionPart)).toEqual(held(plan.parts[1] as SessionPart));
});

const pick = (name: string) =>
  click(
    all("a.pick").find((a) => textOf(a.querySelector(".pick-name")) === name),
    name,
  );
const next = () => click(all("button[type=submit]")[0], "submit");

it("a movement is corrected on the page of its part, a part is added and another removed", async () => {
  const session = await awkward();
  await correct(session);
  await press("Modifier AMRAP 8′");
  await shows("AMRAP");
  await click(all("a.mv-head")[0], "Box jump");
  await shows("Box jump");
  await type("Reps", "12");
  // A part that is touched is read from its pages, which take only the heights of their list, as on the site.
  await click(
    all("label").find((label) => textOf(label) === "60"),
    "60",
  );
  await next();
  await shows("AMRAP");
  await press("OK");
  await says("12 Box jump – 60 cm");

  await press("Ajouter une partie");
  await pick("EMOM");
  await shows("Quelle durée ?");
  await next();
  await shows("EMOM");
  await press("Ajouter un mouvement");
  await pick("Burpee");
  await shows("Burpee");
  await next();
  await shows("EMOM");
  await press("OK");
  await says("Date, scores, RPE et durée");

  // The score of the new part is asked before it is saved.
  await press("Enregistrer");
  await shows("Date, scores, RPE et durée");
  await type("Reps et calories", "100");
  await press("OK");
  await click(
    all("section")
      .find((card) => textOf(card.querySelector("h2")) === "Renfo")
      ?.querySelectorAll("button")[3],
    "Retirer",
  );
  await press("Enregistrer");
  await changed(session);
  const after = await saved(session);
  expect(after.parts.map(({ type }) => type)).toEqual(["strength", "amrap", "emom"]);
  expect(held(after.parts[0] as SessionPart)).toEqual(held(session.parts[0] as SessionPart));
  expect(after.parts[1]).toMatchObject({ rounds: 5, movements: [{ reps: 12 }] });
});

it("a movement that the catalogue lacks is added with the correction, and its data asked for", async () => {
  localStorage.removeItem("movement-requests");
  const session = await awkward();
  await correct(session);
  await press("Modifier AMRAP 8′");
  await shows("AMRAP");
  // The height of the session is not one of the page's.
  await click(all("a.mv-head")[0], "Box jump");
  await shows("Box jump");
  await click(
    all("label").find((label) => textOf(label) === "60"),
    "60",
  );
  await next();
  await shows("AMRAP");
  await press("Ajouter un mouvement");
  await type("Rechercher un mouvement", "Tyre flip");
  await press("Ajouter « Tyre flip » au catalogue");
  await shows("Tyre flip");
  await next();
  await shows("AMRAP");
  await press("OK");
  await press("Enregistrer");
  await changed(session);
  const added = [...(await allMovements(data)).values()].find(({ name }) => name === "Tyre flip");
  expect(JSON.parse(localStorage.getItem("movement-requests") ?? "[]")).toEqual([
    { id: added?.id, name: "Tyre flip", lift: false },
  ]);
});

it("the duration of a session being corrected has a page of its own, which comes back to the date and the scores", async () => {
  const session = await awkward();
  await correct(session);
  await link("Date, scores, RPE et durée");
  await press("Ajouter la durée");
  await shows("Durée de la séance");
  await press("Enregistrer la durée");
  await says("60 min");
  await says("Tours complets");
  await press("Corriger la durée");
  await shows("Durée de la séance");
  await act(async () => back());
  await says("Tours complets");
  await press("OK");
  await press("Enregistrer");
  await changed(session);
  expect(await saved(session)).toMatchObject({ durationSeconds: 3600, durationSource: "typed" });
});

it("sets are added to a lift, and a lift and its sets to a Force part that is added", async () => {
  const session = await awkward();
  await correct(session);
  await press("Modifier Force 12′");
  await shows("Force");
  await press("Ajouter des séries");
  await shows("Quelles séries ?");
  await press("Continuer");
  await shows("Force");
  expect(all("a.mv-head")).toHaveLength(2);
  await press("Ajouter un autre lift");
  await pick("Deadlift");
  await shows("Quelles séries ?");
  await type("Charge", "120");
  await press("Continuer");
  await shows("Force");
  expect(all("section h2").map(textOf)).toEqual(["Back squat", "Deadlift"]);
  await press("OK");
  await press("Enregistrer");
  await changed(session);
  const [force, ...others] = (await saved(session)).parts;
  expect(force).toMatchObject({ type: "strength", times: 1 });
  expect((force as Extract<SessionPart, { type: "strength" }>).sets).toHaveLength(11);
  expect(others.map(held)).toEqual(session.parts.slice(1).map(held));
});

it("a Renfo added to a session says how it goes, and is saved with its sets", async () => {
  const session = await awkward();
  await correct(session);
  await press("Ajouter une partie");
  await pick("Renfo");
  await shows("Renfo");
  expect(textOf(page())).toContain("Ajouter un mouvement");
  await press("Ajouter un mouvement");
  await pick("Push-up");
  await shows("Push-up");
  await next();
  await shows("Renfo");
  await press("OK");
  await press("Enregistrer");
  await changed(session);
  const after = await saved(session);
  expect(after.parts.map(({ type }) => type)).toEqual(["strength", "accessory", "amrap", "accessory"]);
  expect(after.parts.slice(0, 3).map(held)).toEqual(session.parts.map(held));
});

it("what was taken up again can be erased, and the correction goes on from the session as saved", async () => {
  const session = await awkward();
  await correct(session);
  await type("Notes", "Plus tard");
  await act(() => vi.waitFor(async () => expect(await readDraft(data, session.id)).toContain("Plus tard"), 4_000));
  await close();
  await draw();
  await correct(session);
  await press("Effacer");
  expect(field("Notes").value).toBe("Avant");
  await act(() => vi.waitFor(async () => expect(await readDraft(data, session.id)).toBeNull(), 4_000));
});

it("deleting leaves the watch workout of the session, no longer linked", async () => {
  const session = await awkward();
  const workout: Workout = {
    id: newId(),
    provider: "polar",
    sourceId: "1",
    sport: "strength_training",
    startsAt: "2026-12-20T09:00:00.000Z",
    endsAt: "2026-12-20T10:00:00.000Z",
    durationSeconds: 3600,
    averageHeartRate: null,
    maximumHeartRate: null,
    distanceMeters: null,
    zoneSeconds: null,
    zoneLowerLimits: null,
    zoneUpperLimits: null,
    heartRate: null,
    heartRateSource: null,
    device: "",
    sessionId: session.id,
    dismissedSessionId: null,
  };
  await data.write(save(workouts, workout));
  await act(async () => open(`/sessions/${session.id}/delete`));
  await shows("Supprimer cette séance ?");
  await press("Supprimer");
  await act(() => vi.waitFor(async () => expect(await data.all(sessions)).toHaveLength(0), 4_000));
  expect((await data.all(workouts)).map(({ id, sessionId }) => ({ id, sessionId }))).toEqual([
    { id: workout.id, sessionId: null },
  ]);
});

it("what was typed of the correction of a session that is gone goes with it, not that of a new one", async () => {
  const session = await awkward();
  await data.write(save(sessionDrafts, { id: "new", content: '{"parts":[]}' }));
  await correct(session);
  await type("Notes", "Plus tard");
  await act(() => vi.waitFor(async () => expect(await readDraft(data, session.id)).toContain("Plus tard"), 4_000));
  await close();
  await data.write(remove(sessions, session.id));
  await draw();
  await act(async () => open(`/sessions/${session.id}/edit`));
  await says(common("Screen.None"));
  await act(() => vi.waitFor(async () => expect(await readDraft(data, session.id)).toBeNull(), 4_000));
  expect(await readDraft(data, "new")).toBe('{"parts":[]}');
});

it.each([
  ["left as it is", false],
  ["given another score", true],
])("a part marked as a benchmark while a correction waits keeps its mark, the part %s", async (_, rescored) => {
  const session = await awkward();
  await correct(session);
  await type("Notes", "Plus tard");
  if (rescored) {
    await link("Date, scores, RPE et durée");
    await says("Tours complets");
    await type("Tours complets", "7");
    await press("OK");
  }
  await act(() => vi.waitFor(async () => expect(await readDraft(data, session.id)).toContain("Plus tard"), 4_000));
  await close();
  await markPart(session.id, 2, "cindy", "rx");
  const marked = (await saved(session)).parts[2];
  expect(marked).toMatchObject({ benchmarkKey: "cindy" });
  await draw();
  await correct(session);
  await press("Enregistrer");
  await says("Modifié entre-temps");
  expect((await saved(session)).notes).toBe("Avant");
  await press("Enregistrer");
  await act(() => vi.waitFor(async () => expect((await saved(session)).notes).toBe("Plus tard"), 4_000));
  expect((await saved(session)).parts[2]).toMatchObject({ benchmarkKey: "cindy", benchmarkVersion: "rx" });
});
