import { expect, it } from "vitest";
import { type Page, page } from "../src/page";
import { pageAt, pages } from "../src/pages";
import { tabs } from "../src/tabs";

const nothing = () => null;
const some: Page[] = [
  page("/sessions/:id", nothing),
  page("/sessions/new", nothing),
  page("/sessions/:id/parts/:part", nothing),
];

it("finds a page by its address, and what stands for its names", () => {
  expect(pageAt("/sessions/12", some)).toMatchObject({ address: "/sessions/:id", slots: { id: "12" } });
  expect(pageAt("/sessions/12/parts/2", some)?.slots).toEqual({ id: "12", part: "2" });
  expect(pageAt("/sessions/new", some)?.address).toBe("/sessions/new");
  expect(pageAt("/sessions", some)).toBeNull();
});

it("every tab has its screen, and no two files have the same address", () => {
  for (const { address } of tabs) expect(pageAt(address)?.address).toBe(address);
  const addresses = pages.map(({ address }) => address.replaceAll(/:[^/]+/g, ":"));
  expect(addresses.toSorted()).toEqual([...new Set(addresses)].toSorted());
});
