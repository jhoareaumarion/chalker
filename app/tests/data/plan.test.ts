import { afterAll, beforeAll, expect, it } from "vitest";
import { catalogues } from "../../src/catalogues";
import { readPlan, thePlanHistory } from "../../src/data/plan";
import { planHistory } from "../../src/rules/plan-loads";
import { Database } from "../../src/storage/database";
import { openFile } from "../../src/storage/open";
import { sessions } from "../../src/storage/tables";
import { nodeSqlite } from "../storage/node";
import { fillYears } from "./years";

// What a proposal is made from, on two years of an athlete who does not exist.

const today = "2026-12-24";
let data: Database;

beforeAll(async () => {
  data = new Database(await openFile(nodeSqlite()));
  await fillYears(data, { today, years: 2 });
}, 60_000);
afterAll(() => data.close());

it("the database finds the plans that the rule keeps among every session", async () => {
  const expected = planHistory(await data.all(sessions)).map(({ id }) => id);
  expect(expected.length).toBeGreaterThan(5);
  expect((await thePlanHistory(data)).map(({ id }) => id)).toEqual(expected);
});

const [skill] = catalogues.skills.all.map(({ key }) => key) as [string];
const asked = { skills: [skill], types: {}, lifts: [], area: null };

it("a plan is made for what is asked", async () => {
  expect((await readPlan(data, asked, today))?.skills.map(({ key }) => key)).toEqual([skill]);
});

it.each([
  ["an area that is gone", { ...asked, area: "gone" }],
  ["a skill that is gone", { ...asked, skills: ["gone"] }],
  ["nothing", { ...asked, skills: [] }],
])("none is made for %s", async (_, wrong) => {
  expect(await readPlan(data, wrong, today)).toBeNull();
});
