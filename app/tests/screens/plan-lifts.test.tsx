// @vitest-environment happy-dom
import { act } from "react";
import { expect, it, vi } from "vitest";
import { followLinks, open, places } from "../../src/navigation";
import type { Session } from "../../src/rules/session";
import { save } from "../../src/storage/database";
import { records, sessions } from "../../src/storage/tables";
import { record } from "../comparison/made-up";
import {
  all,
  aNewPhone,
  data,
  draft,
  error,
  eyebrow,
  link,
  page,
  press,
  shows,
  textOf,
  texts,
  tick,
} from "./entry-pages";

// A PR session and a Renfo for lifts, planned on the phone: Prs/Session.cshtml, Prs/Renfo.cshtml, Sessions/PrPlan.cshtml
// and Sessions/Plan.cshtml. It is 24 December 2026, 18:30.

vi.mock("../../src/storage/storage", () => import("./entry-storage"));
aNewPhone();
followLinks();

const says = (expected: string) => act(() => vi.waitFor(() => expect(textOf(page())).toContain(expected), 4_000));
const lift = async (name: string) => [...(await data.movements()).values()].find((m) => m.name === name)?.id ?? "";
const aRecord = async (name: string, reps: number, load: number, on: string) =>
  data.write(save(records, { ...record(name, reps, load, on), movementId: await lift(name) }));
const only = async () => {
  const [session, ...others] = await data.all(sessions);
  expect(others).toEqual([]);
  return session as Session;
};
const chooseForPr = async (address = "/prs/session") => {
  await act(async () => open(address));
  await shows("Quels lifts ?");
};
const attempt = async (...lifts: string[]) => {
  await chooseForPr();
  for (const name of lifts) await tick(name);
  await press("Voir la séance");
  await shows("Ta séance");
};

it("says how many lifts when none is chosen", async () => {
  await chooseForPr();
  await press("Voir la séance");
  expect(error()).toEqual(["Choisis 1 à 3 lifts, chacun avec un nombre de reps qu'il permet."]);
});

it("proposes a first PR to an athlete with no record, and plans it without its lifts", async () => {
  await attempt("Back squat");
  expect(eyebrow()).toBe("Séance PR · suggestion");
  await says("Premier PR");
  expect(textOf(page())).toContain("≈ 30 min · 1 lift");
  expect(await draft()).toBeNull();
  await press("Planifier");
  await says("Planifiée");
  const plan = await only();
  expect([plan.isPlanned, plan.performedOn, plan.plannedLifts]).toEqual([true, "2026-12-24", []]);
  expect(plan.parts.map(({ type, isWarmup }) => [type, isWarmup])).toEqual([
    ["accessory", true],
    ["strength", false],
  ]);
  expect(places.get().map(({ address }) => address)).toEqual(["/", `/sessions/${plan.id}`]);
});

it("aims above the record, and follows a record entered while it is proposed", async () => {
  await aRecord("Back squat", 5, 100, "2026-11-14");
  await chooseForPr(`/prs/session/${await lift("Back squat")}/5`);
  expect(textOf(page())).toContain("À battre : 100 kg, le 14 nov. 2026");
  await press("Voir la séance");
  await shows("Ta séance");
  await says("Cible : 102,5 kg");
  await act(async () => {
    await aRecord("Back squat", 5, 110, "2026-12-24");
  });
  // The sets stay as proposed: the card says what they are against the new record, as on the site.
  await says("Aucune série ne bat ton PR. Vise plus de 110 kg pour le battre.");
});

it("writes one session when pressed twice, and says when it cannot", async () => {
  await attempt("Back squat");
  const write = vi.spyOn(data, "write").mockRejectedValueOnce(new Error("The disk is full"));
  await press("Planifier");
  await vi.waitFor(() => expect(error()).toHaveLength(1));
  expect(await data.all(sessions)).toEqual([]);
  write.mockRestore();
  const button = all("button").find((b) => textOf(b) === "Planifier");
  await act(async () => {
    button?.click();
    button?.click();
  });
  await says("Planifiée");
  await only();
});

it("proposes a Renfo for two lifts, says which hinders which, and keeps the first alone", async () => {
  await aRecord("Back squat", 1, 120, "2026-12-01");
  await act(async () => open("/prs/renfo"));
  await shows("Quel PR faire monter ?");
  await tick("Back squat");
  await tick("Deadlift");
  // Two at most: the others wait for one to be unticked.
  expect(all("input[type=checkbox]:not(:disabled)")).toHaveLength(2);
  await press("Voir le renfo");
  await shows("Ta séance");
  expect(eyebrow()).toBe("Renfo Haltéro · suggestion");
  await says("Lifts qui se gênent");
  expect(texts(".list .row-title")).toEqual(["Date"]);
  await press("Garder seulement Back squat");
  await act(() => vi.waitFor(() => expect(textOf(page())).not.toContain("Lifts qui se gênent"), 4_000));
  await press("Planifier");
  await says("Planifiée");
  expect((await only()).plannedLifts).toEqual([await lift("Back squat")]);
});

it("says when the types of work cannot be changed", async () => {
  await act(async () => open("/skills/renfo"));
  await shows("Que veux-tu améliorer ?");
  await tick("Tirage");
  await press("Choisir les skills");
  await shows("Quels skills ?");
  await tick("Ring row");
  await press("Proposer un renfo");
  await shows("Ta séance");
  await link("Type de travail");
  await shows("Type de travail");
  vi.spyOn(data, "write").mockRejectedValueOnce(new Error("The disk is full"));
  const logged = vi.spyOn(console, "error").mockImplementation(() => {});
  await press("Refaire la proposition");
  await vi.waitFor(() => expect(error()).toHaveLength(1));
  logged.mockRestore();
});
