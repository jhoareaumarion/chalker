import { act } from "react";
import { createRoot, type Root } from "react-dom/client";
import { afterEach, beforeEach, expect, vi } from "vitest";
import { App } from "../../src/App";
import { catalogues } from "../../src/catalogues";
import { NEW_SESSION, readDraft } from "../../src/data/sessionDrafts";
import { back, open, places } from "../../src/navigation";
import { newAthlete } from "../../src/rules/athlete";
import type { SessionPart } from "../../src/rules/session";
import { ENTRY } from "../../src/screens/entry/openEntry";
import { Database, save } from "../../src/storage/database";
import { openFile } from "../../src/storage/open";
import { athletes, sessions } from "../../src/storage/tables";
import { nodeSqlite } from "../storage/node";
import { storage } from "./entry-storage";

// The pages of the entry as an athlete sees and taps them, on a real database. A test file that uses them has
// `vi.mock("../../src/storage/storage", () => import("./entry-storage"))`.

export let data: Database;
let root: Root;

export const page = () => document.querySelector("#contenu") as HTMLElement;
export const all = (selector: string) => [...page().querySelectorAll<HTMLElement>(selector)];
/** With the spaces and the signs of a keyboard. */
const plain = (text: string | null | undefined) =>
  text
    ?.replaceAll(/[\u00a0\u202f]/g, " ")
    .replaceAll("’", "'")
    .replaceAll("\u2011", "-")
    .trim() ?? "";
export const textOf = (element: Element | null | undefined) => plain(element?.textContent);
const nameOf = (element: Element) => plain(element.getAttribute("aria-label"));
export const texts = (selector: string) => all(selector).map(textOf);
export const title = () => textOf(page().querySelector("h1"));
export const eyebrow = () => textOf(page().querySelector(".eyebrow"));
export const shows = (expected: string) => act(() => vi.waitFor(() => expect(title()).toBe(expected), 4_000));

export async function click(element: HTMLElement | undefined, name: string) {
  if (!element) throw new Error(`« ${name} » is not on « ${title()} »: ${textOf(page())}`);
  await act(async () => element.click());
}
export const press = (name: string) =>
  click(
    all("button").find((b) => textOf(b) === name || nameOf(b) === name),
    name,
  );
export const pick = (name: string) =>
  click(
    all("a.pick").find((a) => textOf(a.querySelector(".pick-name")) === name),
    name,
  );
export const link = (name: string) =>
  click(
    all("a").find((a) => textOf(a) === name || textOf(a.querySelector(".row-title")) === name),
    name,
  );
/** The field of this label, in its nth occurrence. */
export function field(label: string, at = 0) {
  const named = [
    ...all("label")
      .filter((l) => textOf(l).startsWith(label))
      .map((l) => (l as HTMLLabelElement).control),
    ...all("input, textarea, select").filter((i) => nameOf(i).startsWith(label)),
  ][at];
  if (!named) throw new Error(`No field « ${label} » on « ${title()} »: ${textOf(page())}`);
  return named as HTMLInputElement;
}
export async function type(label: string, value: string, at = 0) {
  const input = field(label, at);
  const own = Object.getOwnPropertyDescriptor(Object.getPrototypeOf(input), "value");
  await act(async () => {
    own?.set?.call(input, value);
    input.dispatchEvent(new Event(input.matches("select") ? "change" : "input", { bubbles: true }));
  });
}
export const tick = (label: string, at = 0) => click(field(label, at), label);
/** Enter, in a field: the main button of the page. */
export const next = async (name = "Continuer") => {
  const button = all("button[type=submit]")[0];
  expect(textOf(button)).toBe(name);
  await click(button, name);
};
export const error = () => texts(".error-msg, .alert-error");

export async function movement(name: string, figures?: () => Promise<void>) {
  await pick(name);
  await shows(name);
  await figures?.();
  await next("Ajouter");
}

export async function start() {
  await act(async () => open(ENTRY));
  await shows("Par quoi ça commence ?");
}

export async function onlySession() {
  await act(() => vi.waitFor(async () => expect(await data.all(sessions)).toHaveLength(1), 4_000));
  const [session] = await data.all(sessions);
  if (!session) throw new Error("Nothing saved");
  expect(places.get().map(({ address }) => address)).toEqual(["/", `/sessions/${session.id}`]);
  expect(await readDraft(data, NEW_SESSION)).toBeNull();
  return { session, part: session.parts[0] as SessionPart };
}

export async function draw() {
  document.body.innerHTML = "<div></div>";
  root = createRoot(document.querySelector("div") as HTMLElement);
  await act(async () => root.render(<App />));
}

export async function close() {
  await act(async () => root.unmount());
  while (places.get().length > 1) back();
}

/** The app is killed, then opened again on the same data. */
export async function kill() {
  await close();
  await draw();
}

export const draft = async () => JSON.parse((await readDraft(data, NEW_SESSION)) ?? "null");

/** A phone with the movements of the seed and nothing else, on 24 December 2026 at 18:30, for each test of the file. */
export function aNewPhone() {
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
}
