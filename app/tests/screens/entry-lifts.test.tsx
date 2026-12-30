// @vitest-environment happy-dom
import { act } from "react";
import { expect, it, vi } from "vitest";
import { back, open } from "../../src/navigation";
import { Decimal } from "../../src/rules/decimal";
import type { AccessoryPart, StrengthPart } from "../../src/rules/session";
import { ENTRY, RENFO_ENTRY } from "../../src/screens/entry/openEntry";
import { save } from "../../src/storage/database";
import { records } from "../../src/storage/tables";
import {
  all,
  aNewPhone,
  click,
  data,
  draft,
  error,
  eyebrow,
  field,
  kill,
  movement,
  next,
  onlySession,
  page,
  pick,
  press,
  shows,
  start,
  textOf,
  texts,
  tick,
  type,
} from "./entry-pages";

// A Force part and a Renfo: the scenarios of the site (tests/Chalker.E2E.Tests/StepsForceTests.cs).

vi.mock("../../src/storage/storage", () => import("./entry-storage"));
aNewPhone();

const named = async (name: string) => {
  const found = [...(await data.movements()).values()].find((each) => each.name === name);
  if (!found) throw new Error(name);
  return found;
};

async function aRecord(lift: string, reps: number, loadKg: string) {
  const at = "2026-12-01T10:00:00.000Z";
  const { id: movementId } = await named(lift);
  const by = { sessionId: null, note: null, notifiedAt: null, createdAt: at, updatedAt: at };
  const performedOn = "2026-12-01";
  await data.write(
    save(records, { id: `${lift}-${reps}`, movementId, reps, loadKg: Decimal.of(loadKg), performedOn, ...by }),
  );
}

const max = () => textOf(page().querySelector(".lift-max"));
const menu = (row: number, name: string) =>
  click(
    [...(all(".mv-item")[row]?.querySelectorAll<HTMLElement>("button") ?? [])].find((b) => textOf(b) === name),
    name,
  );
const toTheEnd = async () => {
  await next();
  await press("Passer");
  await shows("Ta séance");
  await press("Enregistrer la séance");
};

it("a Force part is entered lift by lift, with the load that the % gives", async () => {
  await aRecord("Back squat", 1, "120");
  await start();
  await pick("Force");
  await shows("Durée ou repos ?");
  await next();

  // Lifts only, and none to create.
  await shows("Quel lift ?");
  await vi.waitFor(() => expect(texts("a.pick .pick-name")).toContain("Back squat"));
  expect(texts("a.pick .pick-name")).not.toContain("Burpee");
  await pick("Back squat");
  await shows("Quelles séries ?");
  expect(eyebrow()).toBe("Force · Back squat");
  expect(max()).toBe("1RM 120 kg");
  await tick("En % du 1RM");
  expect(field("Charge").value).toBe("90");
  expect(texts(".hint")).toEqual(["75 % de 120 kg, arrondi à 2,5 kg."]);
  await type("Pourcentage", "85");
  expect(field("Charge").value).toBe("102,5");
  await press("5 % de plus");
  expect(field("Charge").value).toBe("107,5");
  // Typing another load keeps the % prescribed.
  await type("Charge", "100");
  await type("Séries", "4");
  await type("Reps", "3");
  for (const [name, value, message] of [
    ["Charge", "", "Indique la charge, 0 pour le poids du corps."],
    ["Charge", "500,5", "La charge est un nombre de 0,01 à 500 kg, avec 2 décimales au plus."],
    ["Pourcentage", "200", "Le pourcentage du 1RM est un nombre entier, de 1 à 150."],
    ["Reps", "0", "Les reps sont un nombre entier, de 1 à 100."],
    ["Séries", "21", "Une partie Force a de 1 à 20 séries."],
  ] as const) {
    const before = field(name).value;
    await type(name, value);
    await next();
    expect(error()).toEqual([message]);
    expect(field(name).getAttribute("aria-invalid")).toBe("true");
    await type(name, before);
    if (name === "Pourcentage") await type("Charge", "100");
  }
  await next();

  await shows("Back squat");
  expect(max()).toBe("1RM 120 kg");
  expect([texts(".mv-item .row-title"), texts(".mv-sum")]).toEqual([["4 × 3 à 90 %"], ["100 kg"]]);
  await press("Ajouter des séries");
  await tick("En % du 1RM");
  await type("Séries", "1");
  await type("Reps", "1");
  await type("Pourcentage", "95");
  await next();
  await menu(1, "Monter");
  expect(texts(".mv-item .row-title")).toEqual(["1 × 1 à 95 %", "4 × 3 à 90 %"]);
  await click(all(".mv-item a")[0], "1 × 1");
  await type("Reps", "2");
  await next();
  expect(texts(".mv-item .row-title")).toEqual(["1 × 2 à 95 %", "4 × 3 à 90 %"]);

  // A lift without a 1RM: its loads only are typed, with a comma or a point.
  await press("Ajouter un autre lift");
  await shows("Quel lift ?");
  await vi.waitFor(() => expect(texts("a.pick .pick-name")).toContain("Push press"));
  await pick("Push press");
  await shows("Quelles séries ?");
  expect(max()).toBe("");
  expect(texts(".hint")[0]).toBe("Pas encore de 1RM pour ce lift : saisis en kg.");
  expect(field("En % du 1RM").disabled).toBe(true);
  await type("Charge max", "40.5");
  await press("Même charge à chaque série");
  await next();
  await shows("Push press");
  expect([texts(".mv-item .row-title"), texts(".mv-sum")]).toEqual([["5 × 5"], ["40,5 kg"]]);
  await next();

  await shows("Une autre partie ?");
  expect([texts(".part-kind"), texts(".tile-name"), texts(".tile-scheme")]).toEqual([
    ["Force 15′"],
    ["Back squat", "Push press"],
    ["1 × 2", "5 × 5"],
  ]);
  await next();
  await shows("Quelle date ?");
  await toTheEnd();

  const force = (await onlySession()).part as StrengthPart;
  expect(force.capSeconds).toBe(900);
  expect(force.sets.map((s) => `${s.reps} @ ${s.loadKg} / ${s.prescribedPercent}`)).toEqual([
    "2 @ 115 / 95",
    ...Array(4).fill("3 @ 100 / 90"),
    ...Array(5).fill("5 @ 40.5 / null"),
  ]);
  // Its PRs are recorded with it.
  const added = (await data.all(records)).filter((record) => record.sessionId !== null);
  expect(added.map((record) => `${record.reps} @ ${record.loadKg}`).toSorted()).toEqual(["3 @ 100", "5 @ 40.5"]);

  // The page of the session, where the save leads, tells them as on the site.
  await vi.waitFor(() => expect(textOf(page())).toContain("2 nouveaux PR enregistrés !"));
  expect(texts(".alert li").toSorted()).toEqual(["Back squat · 3RM 100 kg", "Push press · 5RM 40,5 kg"]);
});

it("an estimated 1RM says so, and a lift chosen twice shows the sets it has", async () => {
  await aRecord("Back squat", 5, "100");
  await start();
  await pick("Force");
  await next();
  await vi.waitFor(() => expect(texts("a.pick .pick-name")).toContain("Back squat"));
  await pick("Back squat");
  expect(max()).toBe("1RM ≈ estimé à 116,5 kg");
  await tick("En % du 1RM");
  expect(texts(".hint")).toEqual(["75 % de ≈ 116,5 kg, arrondi à 2,5 kg."]);
  await next();
  await press("Ajouter un autre lift");
  await vi.waitFor(() => expect(texts("a.pick .pick-name")).toContain("Back squat"));
  await pick("Back squat");
  await shows("Back squat");
  expect(texts(".mv-item .row-title")).toEqual(["5 × 5 à 75 %"]);

  // Without a set left, it asks for one.
  await menu(0, "Retirer");
  await next();
  expect(error()).toEqual(["Ajoute au moins une série."]);
});

it("a Force part is entered by its max, the loads remembered and its rests", async () => {
  await aRecord("Deadlift", 1, "150");
  await start();
  await pick("Force");
  await tick("Repos entre séries");
  expect(field("1:30").checked).toBe(true);
  await next();
  await shows("Quel lift ?");
  await vi.waitFor(() => expect(texts("a.pick .pick-name")).toContain("Deadlift"));
  await pick("Deadlift");
  await shows("Quelles séries ?");
  await type("Séries", "8");
  await type("Reps", "1");
  const load = (at: number) => field(`Série ${at} : charge en kg`).value;
  const loads = () => [1, 2, 3, 4, 5, 6, 7, 8].map(load);
  expect(all(".load-steps button").every((button) => (button as HTMLButtonElement).disabled)).toBe(true);
  await type("Charge max", "140");
  expect(loads()).toEqual(["", "", "", "", "", "", "", "140"]);
  await type("Série 1 : charge en kg", "100");
  await press("Série 3 : 10 kg de plus");
  await press("Série 3 : 10 kg de plus");
  expect(textOf(page().querySelector("[role=status]"))).toBe("Série 3 : 120 kg");
  await type("Série 6 : charge en kg", "130");
  expect(loads()).toEqual(["100", "", "120", "", "", "130", "", "140"]);
  await type("Série 5 : charge en kg", "1300");
  await next();
  expect(error()).toEqual(["La charge est un nombre de 0,01 à 500 kg, avec 2 décimales au plus."]);
  expect(field("Série 5 : charge en kg").getAttribute("aria-invalid")).toBe("true");
  await type("Série 5 : charge en kg", "");

  // Left in the middle of it, the loads are there again.
  await vi.waitFor(async () => expect((await draft()).typed.line.typing.loads[5]).toBe("130"));
  await kill();
  await act(async () => open(ENTRY));
  await shows("Quelles séries ?");
  expect(loads()).toEqual(["100", "", "120", "", "", "130", "", "140"]);
  await next();

  await shows("Deadlift");
  expect([texts(".mv-item .row-title"), texts(".mv-sum")]).toEqual([["8 × 1"], ["max 140 kg"]]);
  await click(all(".mv-item a")[0], "8 × 1");
  expect(loads()).toEqual(["100", "", "120", "", "", "130", "", "140"]);
  await next();
  await next();
  await shows("Une autre partie ?");
  expect(texts(".part-kind")).toEqual(["Force ≈ 17′ · repos 1:30"]);
  await next();
  await shows("Quelle date ?");
  await toTheEnd();

  const force = (await onlySession()).part as StrengthPart;
  expect([force.capSeconds, force.setRestSeconds]).toEqual([990, 90]);
  expect(force.sets.map((s) => s.loadKg?.toString() ?? null)).toEqual([
    ...["100", null, "120", null, null],
    ...["130", null, "140"],
  ]);
  expect((await data.all(records)).filter((record) => record.sessionId !== null)).toEqual([]);
  await vi.waitFor(() => expect(texts(".part-kind")).toEqual(["Force ≈ 17′ · repos 1:30"]));
  expect(texts(".set-loads")).toEqual(["100 · —non notée · 120 · —non notée · —non notée · 130 · —non notée · 140 kg"]);
  expect(textOf(page().querySelector(".set-loads strong"))).toBe("140 kg");
});

it("a Renfo has rounds in blocks, each movement in reps or in time, and no score", async () => {
  await start();
  await pick("Renfo");
  await shows("Que fais-tu ?");
  expect(eyebrow()).toBe("WOD libre · Partie 1 · Renfo");
  await type("Nombre de rounds", "2");
  await press("Un round de plus");
  await press("Ajouter un mouvement");
  await movement("DB Row", async () => {
    await type("Reps", "12");
    await tick("22,5");
    await tick("×2, une charge par main");
  });
  await movement("Plank", () => type("Charge", "10"));
  await press("Continuer");
  await shows("Que fais-tu ?");
  expect(texts(".mv-sum")).toEqual(["12 reps par bras · 22,5 kg ×2", "0:45 · 10 kg"]);

  await press("Ajouter un autre bloc");
  await shows("Que fait-on dans un round ?");
  expect(eyebrow()).toBe("WOD libre · Partie 1 · Renfo · Bloc 2");
  expect(textOf(page())).not.toContain("Comment tu enchaînes ?");
  await type("Nombre de rounds", "2");
  await press("Ajouter un mouvement");
  await movement("Push-up", async () => {
    await tick("En temps");
    await tick("0:30");
  });
  await press("Continuer");
  expect(texts(".list a.row .small")).toEqual(["12 DB Row par bras, 0:45 Plank"]);
  await next();
  await shows("Une autre partie ?");
  expect(texts(".part-kind")).toEqual(["Renfo"]);
  await next();
  await shows("Quelle date ?");
  await toTheEnd();
  const part = (await onlySession()).part as AccessoryPart;
  expect([part.blockRounds, part.times]).toEqual([[3, 2], 1]);
  expect(part.movements.map((m) => m.quantities.map((q) => `${q.value} ${q.unit}${q.pair ? " ×2" : ""}`))).toEqual([
    ["22.5 kg ×2"],
    ["10 kg", "45 second"],
    ["30 second"],
  ]);
});

it("« Renfo libre » is made of sets that may differ, with a rest after each", async () => {
  await aRecord("Back squat", 5, "50");
  await act(async () => open(RENFO_ENTRY));
  await shows("Que fais-tu ?");
  expect(eyebrow()).toBe("Nouvelle séance · Renfo libre");
  expect(field("En séries").checked).toBe(true);
  await next();
  expect(error()).toEqual(["Ajoute au moins un mouvement."]);
  await press("Ajouter un mouvement");
  await shows("Quels mouvements ?");

  await pick("Back squat");
  await shows("Back squat");
  expect(all(".set-edit")).toHaveLength(3);
  await type("Série 1 : charge", "50");
  await type("Série 2 : reps", "5");
  await type("Série 2 : charge", "52.5");
  expect(field("Série 2 : charge").value).toBe("52,5");
  await type("Série 3 : charge", "500,5");
  await next("OK");
  expect(error()).toEqual(["La charge est un nombre de 0,01 à 500 kg, avec 2 décimales au plus."]);
  expect(field("Série 3 : charge").getAttribute("aria-invalid")).toBe("true");
  await press("Retirer la série 3");
  expect(error()).toEqual([]);
  await press("Ajouter une série");
  expect([field("Série 3 : reps").value, field("Série 3 : charge").value]).toEqual(["5", "52,5"]);

  await type("Série 2 : reps", "");
  await next("OK");
  expect(error()).toEqual(["Indique de 1 à 999 reps."]);
  await type("Série 2 : reps", "5");
  await next("OK");

  // As many sets as the movement beside it; a standard load is chosen.
  await shows("Quels mouvements ?");
  await pick("DB Row");
  await shows("DB Row");
  expect(all(".set-edit")).toHaveLength(3);
  expect(page().querySelectorAll("select")).toHaveLength(3);
  await tick("×2, une charge par main");

  // Killed in the middle of it, the sets are there again.
  await type("Série 2 : charge", "15");
  await vi.waitFor(async () => expect((await draft()).typed.line.rows[1].v).toEqual(["10", "15"]));
  await kill();
  await act(async () => open(RENFO_ENTRY));
  await shows("DB Row");
  expect(field("Série 2 : charge").value).toBe("15");
  await press("Copier la série 1 sur toutes");
  await next("OK");
  await pick("Repos");
  await shows("Combien de repos ?");
  expect(texts(".hint")).toEqual(["De 0:05 à 30:00, après chaque série."]);
  await tick("1:30");
  await next();
  await press("Continuer");

  await shows("Que fais-tu ?");
  expect(texts(".mv-item .row-title")).toEqual(["Back squat", "DB Row", "Repos"]);
  expect(texts(".mv-sum")).toEqual(["10 · 5 · 5 reps · 50 à 52,5 kg", "3 × 10 reps par bras · 12,5 kg ×2", "3 × 1:30"]);

  // In rounds, then in sets again at once: the sets that differ are not lost.
  await tick("En superset");
  expect(field("Nombre de rounds").value).toBe("3");
  expect(texts(".mv-sum")).toEqual(["10 reps · 50 kg", "10 reps par bras · 12,5 kg ×2", "1:30"]);
  await tick("En séries");
  expect(texts(".mv-sum")[0]).toBe("10 · 5 · 5 reps · 50 à 52,5 kg");
  await next();

  // Alone, its date comes right after it.
  await shows("Quelle date ?");
  await toTheEnd();
  const part = (await onlySession()).part as AccessoryPart;
  expect(part.movements.map((m) => [m.reps, m.quantities[0]?.value.toString() ?? null, m.restSeconds])).toEqual([
    [10, "50", null],
    [5, "52.5", null],
    [5, "52.5", null],
    ...Array(3).fill([10, "12.5", null]),
    ...Array(3).fill([null, null, 90]),
  ]);
  const added = (await data.all(records)).filter((record) => record.sessionId !== null);
  expect(added.map((record) => `${record.reps} @ ${record.loadKg}`)).toEqual(["5 @ 52.5"]);
});

it("a part is added after a « Renfo libre », and back from its type returns to the Renfo", async () => {
  await act(async () => open(RENFO_ENTRY));
  await shows("Que fais-tu ?");
  await press("Ajouter une partie");
  expect(error()).toEqual(["Ajoute au moins un mouvement."]);
  await press("Ajouter un mouvement");
  await movement2("Push-up");
  await press("Continuer");
  await press("Ajouter une partie");
  await shows("Et ensuite ?");
  expect(texts(".pick-name")).toEqual(["AMRAP", "EMOM", "For Time", "Force", "Renfo", "Repos", "Texte libre"]);
  await act(async () => back());
  await shows("Que fais-tu ?");
});

/** A movement added with its sets. */
async function movement2(name: string) {
  await pick(name);
  await shows(name);
  await next("OK");
}
