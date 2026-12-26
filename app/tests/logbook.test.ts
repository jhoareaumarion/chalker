import { afterEach, beforeEach, expect, it } from "vitest";
import { closeFormer, logbook } from "../src/logbook";
import { places, restart } from "../src/navigation";
import { IMPORTED, RESTORED } from "../src/storage/open";

const pages = () => places.get().map(({ address }) => address);
const replacedBy = (from: string) => closeFormer({ from } as Parameters<typeof closeFormer>[0]);

beforeEach(() => logbook.set(true));
afterEach(() => {
  logbook.set(null);
  restart("/");
});

it("closes the pages of the former logbook, and leaves the page that replaced it", () => {
  restart("/", "/profile", "/profile/site-copy", "/import");
  replacedBy(IMPORTED);
  expect(pages().at(-1)).toBe("/import");
  expect(pages()).not.toContain("/profile/site-copy");
});

it("leaves the page of the switch, which takes the site by the way of the import", () => {
  restart("/", "/profile", "/switch");
  replacedBy(IMPORTED);
  expect(pages().at(-1)).toBe("/switch");
  expect(pages()).not.toContain("/import");
  // Left on the way: it is opened again.
  restart("/", "/switch", "/sessions/one");
  replacedBy(IMPORTED);
  expect(pages()).toEqual(["/", "/switch"]);
  restart("/", "/switch", "/restore");
  replacedBy(RESTORED);
  expect(pages().at(-1)).toBe("/restore");
});

it("closes nothing on a first arrival", () => {
  logbook.set(false);
  restart("/start", "/switch");
  replacedBy(IMPORTED);
  expect(pages()).toEqual(["/start", "/switch"]);
});
