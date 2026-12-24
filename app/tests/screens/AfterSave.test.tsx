// @vitest-environment happy-dom
import { act } from "react";
import { createRoot, type Root } from "react-dom/client";
import { afterEach, beforeEach, expect, it, vi } from "vitest";
import { catalogues } from "../../src/catalogues";
import { newAthlete } from "../../src/rules/athlete";
import type { RepMaxRecord } from "../../src/rules/rep-max-record";
import type { Session } from "../../src/rules/session";
import { AfterSave, tellSaved } from "../../src/screens/entry/AfterSave";
import { Database, save } from "../../src/storage/database";
import { openFile } from "../../src/storage/open";
import { athletes, records, sessions } from "../../src/storage/tables";
import { forTime, line, quantity, record, session } from "../comparison/made-up";
import { nodeSqlite } from "../storage/node";

const storage = vi.hoisted((): { data: Promise<unknown> } => ({ data: Promise.resolve() }));
vi.mock("../../src/storage/storage", () => ({ database: () => storage.data }));

let data: Database;
let root: Root;
let squat: string;

beforeEach(async () => {
  Object.assign(globalThis, { IS_REACT_ACT_ENVIRONMENT: true });
  vi.useFakeTimers({ toFake: ["Date"], now: new Date("2026-12-24T17:30:00Z") });
  data = new Database(await openFile(nodeSqlite()));
  await data.addSeed(catalogues.movements, catalogues.aliases, new Date().toISOString());
  await data.write(save(athletes, newAthlete()));
  squat = [...(await data.movements()).values()].find((m) => m.name === "Back squat")?.id ?? "";
  storage.data = Promise.resolve(data);
  document.body.innerHTML = "<div></div>";
  root = createRoot(document.querySelector("div") as HTMLElement);
});

afterEach(async () => {
  await act(async () => root.unmount());
  vi.useRealTimers();
  await data.close();
});

const squatRecord = (id: string, load: string, on: string, sessionId: string | null): RepMaxRecord => ({
  ...record("Back squat", 5, load, on),
  id,
  movementId: squat,
  sessionId,
});
const shown = () => document.body.textContent?.replaceAll(/[\u00a0\u202f]/g, " ").replaceAll("’", "'") ?? "";
const show = (id: string, key = "a") => act(async () => root.render(<AfterSave key={key} sessionId={id} />));
const wod = (load: string): Session => {
  const made = session("2026-12-24", [forTime(null, [line("Back squat", [5], [quantity("kg", load)])])]);
  return {
    ...made,
    parts: made.parts.map((part) => ({
      ...part,
      movements: ("movements" in part ? part.movements : []).map((each) => ({ ...each, movementId: squat })),
    })) as Session["parts"],
  };
};

it("the PRs that a save recorded are told on the page of its session, once", async () => {
  const done = wod("60");
  await data.write(
    save(sessions, done),
    save(records, squatRecord("old", "90", "2026-11-01", null)),
    save(records, squatRecord("new", "92.5", "2026-12-24", done.id)),
  );
  tellSaved(done, [squatRecord("new", "92.5", "2026-12-24", done.id)]);
  await show("another");
  expect(shown()).toBe("");

  tellSaved(done, [squatRecord("new", "92.5", "2026-12-24", done.id)]);
  await show(done.id, "b");
  await act(() => vi.waitFor(() => expect(shown()).toContain("1 nouveau PR enregistré !")));
  expect(shown()).toContain("Back squat · 5RM 92,5 kg +2,5 kg");
  await show(done.id, "c");
  expect(shown()).toBe("");
});

it("a WOD whose set beats a PR says which one to attempt", async () => {
  const done = wod("100");
  await data.write(save(sessions, done), save(records, squatRecord("old", "90", "2026-11-01", null)));
  tellSaved(done, []);
  await show(done.id);
  await act(() => vi.waitFor(() => expect(shown()).toContain("Nouveau PR à tenter : Back squat")));
  expect(shown()).toContain("D'après 5 × 100 kg du For Time. Un WOD ne fait pas de record");
});
