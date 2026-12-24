// @vitest-environment happy-dom
import { act } from "react";
import { createRoot, type Root } from "react-dom/client";
import { afterEach, beforeEach, expect, it, vi } from "vitest";
import { App } from "../../src/App";
import { catalogues } from "../../src/catalogues";
import { readMuscleReview } from "../../src/data/muscles";
import { back, open, places } from "../../src/navigation";
import { Database, save } from "../../src/storage/database";
import { openFile } from "../../src/storage/open";
import { achievements, sessions } from "../../src/storage/tables";
import * as made from "../comparison/made-up";
import { nodeSqlite } from "../storage/node";

// The pages of the skills and the muscle review, on a real database with the catalogues of the app.

const storage = vi.hoisted((): { data: Promise<unknown> } => ({ data: Promise.resolve() }));
vi.mock("../../src/storage/storage", () => ({ database: () => storage.data }));

const TODAY = "2026-12-12";

let data: Database;
let root: Root;

const onScreen = () => document.querySelector("#contenu");
const shows = (text: string) => act(() => vi.waitFor(() => expect(onScreen()?.textContent).toContain(text)));
const go = (address: string) => act(async () => open(address));

const reach = (skillKey: string, level: number) =>
  data.write(
    save(achievements, {
      id: `00000000-0000-4000-8000-${String(level).padStart(12, "0")}`,
      skillKey,
      level,
      achievedOn: "2026-10-02",
      note: null,
      createdAt: made.CREATED,
      updatedAt: made.CREATED,
    }),
  );

beforeEach(async () => {
  Object.assign(globalThis, { IS_REACT_ACT_ENVIRONMENT: true });
  data = new Database(await openFile(nodeSqlite()));
  await data.addSeed(catalogues.movements, catalogues.aliases, made.CREATED);
  storage.data = Promise.resolve(data);
  window.scrollTo = () => {};
  document.body.innerHTML = "<div></div>";
  root = createRoot(document.querySelector("div") as HTMLElement);
  await act(async () => root.render(<App />));
});

afterEach(async () => {
  await act(async () => {
    while (places.get().length > 1) back();
    root.unmount();
  });
});

it("the tree and the page of a skill say where the athlete stands, and follow the data", async () => {
  await go("/skills");
  await shows("Arbre Tirage");
  expect(onScreen()?.querySelector('a[href="#/skills/ring-row"]')?.getAttribute("aria-label")).toContain("Disponible");

  await act(() => reach("ring-row", 3));
  await act(() => vi.waitFor(() => expect(onScreen()?.querySelector(".node.is-progress")).not.toBeNull()));

  await go("/skills/ring-row");
  await shows("En progrès · 3/10 reps, depuis le 2 octobre 2026");
  expect(onScreen()?.querySelector("h1")?.textContent).toBe("Ring row");
});

it("an address that no skill has says that there is nothing", async () => {
  await go("/skills/tree/juggling");
  await shows("Rien à afficher");
  await go("/skills/juggling");
  await shows("Rien à afficher");
});

it("the muscle review of an athlete without a session asks for one", async () => {
  await go("/muscles");
  await shows("Enregistre une première séance");
});

it("the muscle review reads the weeks of its day, and since when the athlete trains", async () => {
  const lifts = [...(await data.movements()).values()];
  const backSquat = lifts.find((movement) => movement.name === "Back squat");
  expect(backSquat).toBeDefined();
  const squatsOn = (day: string) =>
    save(
      sessions,
      made.session(day, [made.strength([made.set("Back squat", 5, 100, { movementId: backSquat?.id ?? "" })])]),
    );
  await data.write(squatsOn("2026-01-05"), squatsOn("2026-12-10"));

  const review = await readMuscleReview(data, TODAY);

  expect(review.historyDays).toBe(21);
  expect(review.worked.quads?.map((session) => session.performedOn)).toEqual(["2026-12-10"]);
});
