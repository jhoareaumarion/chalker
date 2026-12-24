// @vitest-environment happy-dom
import { act } from "react";
import { expect, it, vi } from "vitest";
import { catalogues } from "../../src/catalogues";
import { allMovements } from "../../src/data/shared";
import { back, followLinks, open, places } from "../../src/navigation";
import { newAthlete } from "../../src/rules/athlete";
import { newSessionRecord } from "../../src/rules/new-session";
import type { AmrapPart, Session } from "../../src/rules/session";
import { newPartForm, newQuantityForm, type PartForm } from "../../src/rules/session-form";
import { allMarks } from "../../src/screens/sessions/readSessions";
import { save } from "../../src/storage/database";
import { newId } from "../../src/storage/ids";
import { sessions } from "../../src/storage/tables";
import {
  all,
  aNewPhone,
  data,
  draft,
  error,
  eyebrow,
  field,
  link,
  movement,
  next,
  page,
  pick,
  press,
  shows,
  textOf,
  texts,
  type,
} from "./entry-pages";

// Planning a session: « Refaire un autre jour » (CopySessionTests.cs), a plan that is moved, and the days around midnight.
// It is 24 December 2026, 18:30.

vi.mock("../../src/storage/storage", () => import("./entry-storage"));
aNewPhone();
followLinks();

const says = (expected: string) => act(() => vi.waitFor(() => expect(textOf(page())).toContain(expected), 4_000));
const id = async (name: string) =>
  [...(await allMovements(data)).values()].find((found) => found.name === name)?.id as string;

/** A session saved at this date: a plan when it is to come. */
async function saved(performed: string, ...parts: PartForm[]): Promise<Session> {
  const { recorded, errors } = newSessionRecord(
    { performed, notes: "Bonne séance", rpe: 7, parts },
    {
      movements: await allMovements(data),
      catalogue: catalogues.movements,
      benchmarks: catalogues.benchmarks,
      athlete: newAthlete(),
      athleteId: "athlete",
      records: [],
    },
    new Date().toISOString(),
    "2026-12-24T18:30:00",
    newId,
  );
  if (!recorded) throw new Error(JSON.stringify(errors));
  await data.write(save(sessions, recorded.session));
  return recorded.session;
}
const renfo = async () =>
  newPartForm({
    type: "accessory",
    times: "3",
    movements: [await id("DB Row")],
    reps: ["12"],
    qty: [newQuantityForm(0, { unit: "kg", value: "12,5" })],
  });
const amrap = async (done = true) =>
  newPartForm({
    type: "amrap",
    durationMin: "12",
    movements: [await id("Burpee")],
    reps: ["10"],
    ...(done && { rounds: "5", extraReps: "4" }),
  });
const others = async (...known: Session[]) =>
  (await data.all(sessions)).filter((session) => !known.some((one) => one.id === session.id));
const again = async (session: Session) => {
  await act(async () => open(`/sessions/${session.id}`));
  await says("Refaire un autre jour");
  await link("Refaire un autre jour");
  await shows("Ta séance");
};
const at = async (time: string) => {
  vi.setSystemTime(new Date(time));
  await act(async () => document.dispatchEvent(new Event("visibilitychange")));
};

it("a Renfo done again is planned the next day at the same time, in one tap", async () => {
  const done = await saved("2026-12-03T10:30", await renfo());
  await again(done);
  expect(eyebrow()).toBe("Refaire une séance");
  expect(textOf(page())).toContain("Copie de ta séance du jeu. 3 déc. Rien n'est enregistré pour l'instant.");
  expect(textOf(page())).toContain("Ven. 25 déc. 2026, 10:30");
  expect(texts(".part-kind")).toEqual(["3× Renfo"]);
  expect(textOf(page())).not.toContain("RPE");
  expect(field("Notes").value).toBe("");
  expect(await others(done)).toEqual([]);

  await press("Planifier");
  await says("Planifiée");
  const [plan] = (await others(done)) as [Session];
  expect(places.get().map(({ address }) => address)).toEqual(["/", `/sessions/${plan.id}`]);
  expect([plan.isPlanned, plan.performedOn, plan.performedAt, plan.rpe, plan.notes]).toEqual([
    true,
    "2026-12-25",
    "10:30:00",
    null,
    null,
  ]);
  expect(plan.parts[0]?.movements.every((line) => line.quantities[0]?.value.toString() === "12.5")).toBe(true);
  expect(await draft()).toBeNull();
  // A plan is done again too, and it is not validated before its day.
  expect(texts(".btn-row a")).toEqual(["Refaire un autre jour"]);
});

it("a WOD done again is logged now: its score, then its RPE, are asked before it is saved", async () => {
  const done = await saved("2026-12-03T10:30", await amrap());
  await again(done);
  expect(textOf(page())).toContain("jeu. 3 déc., sans son score ni son RPE.");
  expect(texts(".row-title")).toEqual(["Date"]);
  expect(texts(".session-head strong")).toEqual([""]);
  await press("Continuer");
  await shows("Date et score");
  await next();
  expect(error()).toEqual(["Indique au moins un tour complet ou une rep."]);
  await type("Tours complets", "6");
  await next();
  await shows("Comment était ta séance, dans son ensemble ?");
  await press("Passer");
  await shows("Ta séance");
  expect(texts(".session-head strong")).toEqual(["6t"]);
  await press("Enregistrer la séance");
  await says("6t");
  const [session] = (await others(done)) as [Session];
  expect([session.isPlanned, session.performedOn, (session.parts[0] as AmrapPart).rounds]).toEqual([
    false,
    "2026-12-24",
    6,
  ]);
});

it("the date decides: a WOD done again is planned once it is to come", async () => {
  const done = await saved("2026-12-03T10:30", await amrap());
  await again(done);
  await link("Date");
  await type("Date", "2026-12-27T09:00");
  await shows("Quelle date ?");
  await next("OK");
  await shows("Ta séance");
  await press("Planifier");
  await says("Planifiée");
  const [plan] = (await others(done)) as [Session];
  expect([plan.isPlanned, (plan.parts[0] as AmrapPart).rounds]).toEqual([true, null]);
});

it("a part is added to the copy, moved and removed, and the arrow of the phone comes back to the summary", async () => {
  const done = await saved("2026-12-03T10:30", await renfo());
  await again(done);
  expect(all("details.line-menu")).toHaveLength(0);
  await press("Ajouter une partie");
  await shows("Et ensuite ?");
  await pick("AMRAP");
  await shows("Quelle durée ?");
  await act(async () => back());
  await act(async () => back());
  await shows("Ta séance");
  expect(texts(".part-kind")).toEqual(["3× Renfo"]);

  await press("Ajouter une partie");
  await pick("AMRAP");
  await next();
  await movement("Burpee");
  await press("Continuer");
  await next();
  await shows("Ta séance");
  expect(texts(".part-kind")).toEqual(["3× Renfo", "AMRAP 12′"]);
  await press("Descendre");
  expect(texts(".part-kind")).toEqual(["AMRAP 12′", "3× Renfo"]);
  await press("Retirer");
  expect(texts(".part-kind")).toEqual(["3× Renfo"]);
  expect(textOf(document.activeElement)).toBe("Ajouter une partie");

  await act(async () => back());
  expect(places.get().at(-1)?.address).toBe(`/sessions/${done.id}`);
  expect(await others(done)).toEqual([]);
});

it("the copy left halfway goes on, and never takes the place of the copy of another session", async () => {
  const [first, second] = [
    await saved("2026-12-03T10:30", await renfo()),
    await saved("2026-12-04T10:30", await amrap()),
  ];
  await again(first);
  await type("Notes", "Chez moi");
  await act(async () => back());
  await vi.waitFor(async () => expect((await draft())?.notes).toBe("Chez moi"));

  await act(async () => open(`/sessions/${second.id}/again`));
  await says("Tu as une séance commencée");
  await act(async () => back());
  await act(async () => open(`/sessions/${first.id}/again`));
  await says("Saisie reprise");
  expect(field("Notes").value).toBe("Chez moi");
  await press("Effacer");
  await vi.waitFor(() => expect(field("Notes").value).toBe(""));
});

it("a plan that cannot be written says so and keeps what was typed, and two presses write one", async () => {
  const done = await saved("2026-12-03T10:30", await renfo());
  await again(done);
  await type("Notes", "Au box");
  await vi.waitFor(async () => expect((await draft())?.notes).toBe("Au box"));
  const write = vi.spyOn(data, "write").mockRejectedValueOnce(new Error("The disk is full"));
  await press("Planifier");
  await vi.waitFor(() => expect(error()).toHaveLength(1));
  expect(await others(done)).toEqual([]);
  expect(field("Notes").value).toBe("Au box");
  expect((await draft())?.notes).toBe("Au box");
  write.mockRestore();

  const button = all("button").find((b) => textOf(b) === "Planifier");
  await act(async () => {
    button?.click();
    button?.click();
  });
  await says("Planifiée");
  expect(await others(done)).toHaveLength(1);
});

it("a plan whose time comes while it is on screen is not saved as done without its RPE", async () => {
  const done = await saved("2026-12-03T00:10", await renfo());
  await at("2026-12-24T23:50:00");
  await again(done);
  await says("Ven. 25 déc. 2026, 00:10");
  await at("2026-12-25T00:12:00");
  // At midnight it is drawn again; an instant before, the button is still that of a plan.
  await link("Date");
  await type("Date", "2026-12-25T00:15");
  await next("OK");
  await shows("Ta séance");
  vi.setSystemTime(new Date("2026-12-25T00:16:00"));
  await press("Planifier");
  await shows("Quelle date ?");
  expect(await others(done)).toEqual([]);
  await next();
  await shows("Comment était ta séance, dans son ensemble ?");
});

it("a plan is moved to a day that has one, and never to a day gone by", async () => {
  const [plan, other] = [
    await saved("2026-12-26T10:30", await amrap(false)),
    await saved("2026-12-27T18:00", await renfo()),
  ];
  const change = async () => {
    await act(async () => open(`/sessions/${plan.id}/edit`));
    await says("Modification en cours");
    await link("Date");
    await shows("Date");
  };
  await change();
  await type("Date", "2026-12-23T10:30");
  await next("OK");
  await press("Enregistrer");
  await vi.waitFor(() => expect(error()).toHaveLength(1));
  expect((await data.find(sessions, plan.id))?.performedOn).toBe("2026-12-26");
  await type("Date", "2026-12-27T10:30");
  await next("OK");
  await press("Enregistrer");
  await says("Dim. 27 déc. 2026");
  const marks = (await allMarks(data)).map(({ id: of, performedOn, planned }) => [of, performedOn, planned]);
  expect(marks).toEqual([
    [other.id, "2026-12-27", true],
    [plan.id, "2026-12-27", true],
  ]);
});

it("a plan open when its day comes is validated, with its score", async () => {
  const plan = await saved("2026-12-25T10:30", await amrap(false));
  await act(async () => open(`/sessions/${plan.id}/edit`));
  await says("Enregistrer");
  await at("2026-12-25T00:01:00");
  await press("Continuer");
  await shows("Quelle date ?"); // 10:30 is still to come
  await type("Date", "2026-12-25T00:00");
  await shows("Date et score");
  await type("Tours complets", "4");
  await press("Continuer");
  await press("Enregistrer sans RPE");
  await vi.waitFor(async () => expect((await data.find(sessions, plan.id))?.isPlanned).toBe(false));
  await says("4t");
});
