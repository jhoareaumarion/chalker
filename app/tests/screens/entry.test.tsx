// @vitest-environment happy-dom
import { act } from "react";
import { expect, it, vi } from "vitest";
import { back, open, places } from "../../src/navigation";
import type { AmrapPart, EmomPart, ForTimePart } from "../../src/rules/session";
import { newStepsLine, newStepsPart } from "../../src/rules/steps-rules";
import { ENTRY, openFilledEntry } from "../../src/screens/entry/openEntry";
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
  link,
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

// The scenarios of the site (tests/Chalker.E2E.Tests/StepsTests.cs), on the pages of the app and a real database: the
// same answers are refused with the same words, and the same session is saved.

vi.mock("../../src/storage/storage", () => import("./entry-storage"));
aNewPhone();

it("an AMRAP is entered step by step, and going back loses nothing", async () => {
  await start();
  await pick("AMRAP");
  await shows("Quelle durée ?");
  expect(page().querySelector("[role=spinbutton]")?.getAttribute("aria-valuenow")).toBe("12");

  // A refused value is said on its own page.
  await type("Nombre de fois", "11");
  await next();
  await shows("Quelle durée ?");
  expect(error()).toEqual(["Le nombre de fois va de 1 à 10."]);
  await type("Nombre de fois", "1");
  await press("Une fois de plus");
  await next();

  // A search without accents, by another name; the figures are asked at once, only those that the movement takes.
  await shows("Quels mouvements ?");
  await type("Rechercher un mouvement", "tractión");
  await vi.waitFor(() => expect(texts("a.pick .pick-name")).toContain("Pull-up"));
  expect(texts("a.pick .pick-name")).not.toContain("Burpee");
  await type("Rechercher un mouvement", "");
  await movement("American kettlebell swing", async () => {
    await type("Reps", "0");
    await next("Ajouter");
    expect(error()).toEqual(["Indique de 1 à 999 reps."]);
    await tick("15");
    expect(field("Reps").value).toBe("15");
    await tick("24");
    await tick("×2, une charge par main");
  });
  expect(texts(".pick-note").slice(0, 1)).toEqual(["15 reps · 24 kg ×2"]);
  await movement("Row erg");
  await movement("Burpee");
  await next2("Continuer");

  await shows("Que fait-on dans un tour ?");
  expect(texts(".mv-item .row-title")).toEqual(["American kettlebell swing", "Row erg", "Burpee"]);
  expect(texts(".mv-sum")).toEqual(["15 reps · 24 kg ×2", "10 cal", "10 reps"]);
  await click(
    all(".mv-item:nth-child(3) button").find((b) => textOf(b) === "Monter"),
    "Monter",
  );
  expect(texts(".mv-item .row-title")).toEqual(["American kettlebell swing", "Burpee", "Row erg"]);
  // Correcting a line comes back to the list.
  await link("Row erg");
  await shows("Row erg");
  await type("Calories", "20", 1);
  await next("Enregistrer");
  expect(texts(".mv-sum")[2]).toBe("20 cal");

  await act(async () => back());
  await shows("Quels mouvements ?");
  await act(async () => back());
  await shows("Quelle durée ?");
  expect(field("Nombre de fois").value).toBe("2");
  await next();
  await shows("Que fait-on dans un tour ?");
  await next();

  await shows("Une autre partie ?");
  expect(eyebrow()).toBe("WOD libre · 1 partie");
  expect(texts(".part-kind")).toEqual(["2× AMRAP 12′"]);
  expect(texts(".tile-scheme")).toEqual(["15 · 24 kg ×2", "10", "20 cal"]);
  await next();

  await shows("Date et score");
  expect(eyebrow()).toBe("WOD libre · 2× AMRAP 12′");
  await next();
  expect(error()).toEqual(["Indique au moins un tour complet ou une rep."]);
  await type("Tours complets", "5");
  await type("American kettlebell swing", "16");
  await next();
  expect(error()).toEqual(["American kettlebell swing : un nombre entier de 0 à 15."]);
  await type("American kettlebell swing", "12");
  expect(textOf(page().querySelector("output"))).toBe("5t + 12");
  await next();

  await shows("Comment était ta séance, dans son ensemble ?");
  await click(all("input[type=radio]")[6], "7");
  await next();
  await shows("Ta séance");
  expect(texts(".session-head strong")).toEqual(["5t + 12"]);
  expect(textOf(page())).toContain("Assez difficile");
  expect(textOf(page())).toContain("Jeu. 24 déc. 2026, 18:30");
  await type("Notes", "Au parc");
  await press("Enregistrer la séance");

  const { session, part } = await onlySession();
  const amrap = part as AmrapPart;
  expect([session.isPlanned, session.rpe, session.notes]).toEqual([false, 7, "Au parc"]);
  expect([amrap.durationSeconds, amrap.times, amrap.rounds, amrap.extraReps]).toEqual([720, 2, 5, 12]);
  expect(amrap.lastRoundReps).toEqual([12, 0, 0]);
  expect(amrap.movements.map((line) => line.reps)).toEqual([15, 10, null]);
  expect(amrap.movements.map((l) => l.quantities.map((q) => [q.unit, q.value.toString(), q.pair]))).toEqual([
    [["kg", "24", true]],
    [],
    [["cal", "20", false]],
  ]);

  // Saved, it is no draft any more.
  await start();
  expect(textOf(page())).not.toContain("Saisie reprise");
});

/** « Continuer » where it submits nothing: the page of the movements. */
const next2 = press;

it("an EMOM has a total, movements with their duration and one score", async () => {
  await start();
  await pick("EMOM");
  await shows("Quelle durée ?");
  await tick("12");
  await next();
  await movement("American kettlebell swing", () => tick("24"));
  expect(texts(".pick-note").slice(0, 1)).toEqual(["1:00 · 24 kg"]);
  await movement("Row erg");
  await movement("Burpee", () => tick("0:30"));
  await press("Continuer");

  // A minute that is not filled is said, then corrected.
  await shows("Que fait-on à chaque minute ?");
  await next();
  expect(error()).toEqual(["Burpee fait 30 s. Les mouvements qui partagent une minute doivent faire 60 s en tout."]);
  await act(async () => back());
  await shows("Quels mouvements ?");
  await movement("Pull-up", () => tick("0:30"));
  await press("Continuer");
  expect(texts(".mv-sum")).toEqual(["1:00 · 24 kg", "1:00", "0:30", "0:30"]);
  expect(textOf(page())).toContain("Un passage de 3:00");
  expect(textOf(page().querySelector("output"))).toBe("4 fois");
  await next();
  expect(texts(".part-kind")).toEqual(["EMOM 12′"]);
  await next();
  await shows("Date et score");
  await next();
  expect(error()).toEqual(["Indique ton résultat, en reps."]);
  await type("Reps et calories en tout", "130");
  await next();
  await next();
  await shows("Ta séance");
  expect(texts(".session-head strong")).toEqual(["130 reps"]);
  await press("Enregistrer la séance");

  const emom = (await onlySession()).part as EmomPart;
  expect([emom.intervalSeconds * emom.intervalCount, emom.totalReps]).toEqual([720, 130]);
  expect(emom.movements.map((line) => line.intervalSeconds)).toEqual([60, 60, 30, 30]);
  expect(emom.movements.map((line) => line.reps)).toEqual([null, null, null, null]);
});

it("a buy-in comes before a movement in max reps, and the score is a number of reps", async () => {
  await start();
  await pick("AMRAP");
  await tick("Commencer par un buy-in");
  await next();
  await shows("Quel buy-in ?");
  await next();
  expect(error()).toHaveLength(1);
  await press("Ajouter un mouvement");
  await movement("Row erg", () => tick("15"));
  await press("Continuer");
  await shows("Quel buy-in ?");
  await next();
  await shows("Quels mouvements ?");
  await movement("Burpee", async () => {
    await tick("Max reps");
    expect(textOf(page())).toContain("Autant de reps que possible dans le temps qui reste après le buy-in.");
  });
  await press("Continuer");
  await shows("Que fait-on dans un tour ?");
  expect(texts(".mv-sum")).toEqual(["Max reps"]);
  await next();
  await next();
  await shows("Date et score");
  await type("Reps en tout", "87");
  await next();
  await press("Passer");
  await shows("Ta séance");
  expect(texts(".tile-scheme")).toEqual(["Buy-in 15 cal", "Max reps"]);
  expect(texts(".session-head strong")).toEqual(["87 reps"]);
  await press("Enregistrer la séance");
  const amrap = (await onlySession()).part as AmrapPart;
  expect([amrap.rounds, amrap.extraReps]).toEqual([0, 87]);
  expect(amrap.movements.map((line) => line.isBuyIn)).toEqual([true, false]);
});

it("an erg is in max calories or metres, and the score is in that unit", async () => {
  await start();
  await pick("AMRAP");
  await next();
  await movement("Row erg", async () => {
    await tick("Max cal");
    expect(textOf(page())).toContain("Autant de calories que possible dans le temps.");
    expect(textOf(page())).not.toContain("Valeurs courantes");
    await tick("Mètres");
    expect(textOf(page())).toContain("Autant de mètres que possible dans le temps.");
  });
  await press("Continuer");
  await shows("Que fait-on dans un tour ?");
  expect(texts(".mv-sum")).toEqual(["Max distance"]);
  expect(textOf(page())).toContain("ton score sera un nombre de mètres.");
  await next();
  await next();
  await shows("Date et score");
  await next();
  expect(error()).toEqual(["Indique ton score."]);
  await type("Mètres en tout", "2450");
  await next();
  await press("Passer");
  await shows("Ta séance");
  expect(texts(".tile-scheme")).toEqual(["Max distance"]);
  expect(texts(".session-head strong")).toEqual(["2 450 m"]);
  await press("Enregistrer la séance");
  const amrap = (await onlySession()).part as AmrapPart;
  expect([amrap.rounds, amrap.extraReps]).toEqual([0, 2450]);
  expect(amrap.movements).toMatchObject([{ maxUnit: "m", reps: null, quantities: [] }]);
});

it("an EMOM has movements in max, and one total", async () => {
  await start();
  await pick("EMOM");
  await next();
  await movement("Double under", async () => {
    await tick("Max reps");
    expect(textOf(page())).toContain("Tu notes un seul total à la fin de l'EMOM.");
  });
  await movement("Row erg", () => tick("Max cal"));
  await movement("Burpee");
  await press("Continuer");
  expect(texts(".mv-sum")).toEqual(["1:00 · max reps", "1:00 · max cal", "1:00"]);
  await next();
  await next();
  await shows("Date et score");
  await type("Reps et calories en tout", "399");
  await next();
  await press("Passer");
  await shows("Ta séance");
  expect(texts(".tile-scheme")).toEqual(["Max reps", "Max cal", "10"]);
  expect(texts(".session-head strong")).toEqual(["399 reps"]);
  await press("Enregistrer la séance");
  const { part } = await onlySession();
  expect(part).toMatchObject({ type: "emom", totalReps: 399 });
  expect(part.movements.map((set) => [set.reps, set.maxUnit])).toEqual([
    [null, "reps"],
    [null, "cal"],
    [null, undefined],
  ]);
});

it("a Renfo has sets of max reps, with the reps done", async () => {
  await start();
  await pick("Renfo");
  await shows("Que fais-tu ?");
  await tick("En séries");
  await press("Ajouter un mouvement");
  await link("Pull-up");
  await tick("Max reps");
  expect(textOf(page())).toContain("Séance à venir : laisse les reps vides");
  await press("OK");
  await press("Continuer");
  expect(texts(".mv-sum")).toEqual(["3 × max reps"]);
  await link("Pull-up");
  await type("Série 1 : reps", "12");
  await type("Série 2 : reps", "9");
  expect(textOf(page())).not.toContain("Séance à venir");
  await press("OK");
  expect(texts(".mv-sum")).toEqual(["12 · 9 · – reps · max"]);
  await next();
  await next();
  await shows("Quelle date ?");
  await next();
  await press("Passer");
  await shows("Ta séance");
  await press("Enregistrer la séance");
  const { part } = await onlySession();
  expect(part.movements.map((set) => [set.reps, set.maxUnit])).toEqual([
    [12, "reps"],
    [9, "reps"],
    [null, "reps"],
  ]);
});

it("a WOD to come asks neither a score nor the RPE, and is planned", async () => {
  await start();
  await pick("AMRAP");
  await next();
  await movement("Burpee");
  await press("Continuer");
  await next();
  await next();
  await type("Tours complets", "5");
  await type("Date", "2026-12-26T18:00");
  await shows("Quelle date ?");
  await next();
  await shows("Ta séance");
  expect(textOf(page())).not.toContain("RPE");
  await press("Planifier");
  const { session, part } = await onlySession();
  expect([session.isPlanned, session.rpe, (part as AmrapPart).rounds]).toEqual([true, null, null]);
});

it("a For Time in two blocks, stopped by its cap, says what was missing", async () => {
  await start();
  await pick("For Time");
  await shows("Quel time cap ?");
  await tick("15");
  await next();
  await shows("Que fait-on dans un round ?");
  await type("Nombre de rounds", "3");
  await press("Ajouter un mouvement");
  await movement("Thruster", () => type("Charge", "52,5"));
  await press("Continuer");
  await press("Ajouter un autre bloc");
  await shows("Que fait-on dans un round ?");
  expect(eyebrow()).toBe("WOD libre · Partie 1 · For Time · Bloc 2");
  expect(texts(".row-title")).toEqual(["Bloc 1 · 3 rounds"]);
  await press("Ajouter un mouvement");
  await movement("Box jump");
  await press("Continuer");
  await next();
  await shows("Une autre partie ?");
  await next();
  await tick("Cap atteint");
  await type("Reps manquantes", "12");
  await next();
  await press("Passer");
  await press("Enregistrer la séance");
  const part = (await onlySession()).part as ForTimePart;
  expect(part.movements[0]?.quantities.map((q) => q.value.toString())).toEqual(["52.5"]);
  expect(part.repsMissing).toBe(12);
});

it("a carry is counted in metres, with its load", async () => {
  await start();
  await pick("For Time");
  await press("Pas de time cap");
  await press("Ajouter un mouvement");
  await movement("KB Farmer carry", async () => {
    expect(field("Distance").value).toBe("50");
    await tick("24");
    await tick("×2, une charge par main");
  });
  expect(texts(".pick-note").slice(0, 1)).toEqual(["50 m · 24 kg ×2"]);
  await press("Continuer");
  await next();
  await next();
  await type("Temps", "5:30");
  await next();
  await press("Passer");
  await press("Enregistrer la séance");
  const part = (await onlySession()).part as ForTimePart;
  const saved = part.movements[0]?.quantities.map((q) => `${q.value.toString()} ${q.unit} ${q.pair}`);
  expect(saved?.toSorted()).toEqual(["24 kg true", "50 m false"]);
});

it.each(["52,5", "52.5"])("a load typed %s is 52.5 kg, never 525, and no line of a WOD is a record", async (typed) => {
  await start();
  await pick("For Time");
  await press("Pas de time cap");
  await press("Ajouter un mouvement");
  await movement("Back squat", async () => {
    await type("Reps", "5");
    await type("Charge", typed);
  });
  await press("Continuer");
  await next();
  await next();
  await type("Temps", "5:30");
  await next();
  await press("Passer");
  await press("Enregistrer la séance");
  const { part } = await onlySession();
  expect((part as ForTimePart).movements[0]?.quantities[0]?.value.toString()).toBe("52.5");
  expect(await data.all(records)).toEqual([]);
});

it("the app killed in the middle of a page, all that was typed is there again", async () => {
  await start();
  await pick("AMRAP");
  await next();
  await movement("Burpee");
  await pick("Wall ball");
  await shows("Wall ball");
  await type("Reps", "37");
  // Without the end of a page: Android ends the process.
  await vi.waitFor(async () => expect((await draft()).typed.line.n).toBe("37"), 5_000);
  await kill();
  await act(async () => open(ENTRY));
  await shows("Wall ball");
  expect(textOf(page())).toContain("Saisie reprise");
  expect(field("Reps").value).toBe("37");
  await next("Ajouter");
  expect(texts(".pick-note").slice(0, 2)).toEqual(["10 reps", expect.stringContaining("37 reps")]);

  // Erased, it begins again.
  await kill();
  await act(async () => open(ENTRY));
  await shows("Quels mouvements ?");
  await press("Effacer");
  await shows("Par quoi ça commence ?");
  await vi.waitFor(async () => expect(await draft()).toBeNull());
});

it("a page left with back leaves its draft, and an entry opened and left leaves none", async () => {
  await start();
  await act(async () => back());
  expect(places.get()).toHaveLength(1);
  expect(await draft()).toBeNull();

  await start();
  await pick("AMRAP");
  await act(async () => back());
  await shows("Par quoi ça commence ?");
  await act(async () => back());
  expect(places.get()).toHaveLength(1);
  await vi.waitFor(async () => expect((await draft())?.parts[0]?.type).toBe("amrap"));
});

it("an entry opened with its parts begins at its score, and never takes the place of another one", async () => {
  const burpee = [...(await data.movements()).values()].find((m) => m.name === "Burpee");
  if (!burpee) throw new Error("No burpee");
  const base = { ...newStepsPart("for_time"), withCap: false };
  const part = {
    ...base,
    blocks: [
      {
        rounds: "1",
        lift: null,
        lines: [
          {
            ...newStepsLine(
              base,
              { id: burpee.id, name: "Burpee", defaultUnit: null, implements: null, isRest: false },
              "",
              "",
            ),
            n: "100",
          },
        ],
      },
    ],
  };
  await start();
  await pick("AMRAP");
  await act(async () => back());
  await act(async () => back());

  await act(async () => openFilledEntry([part], "Benchmark · Made up · Rx"));
  await shows("Benchmark · Made up · Rx");
  expect(textOf(page())).toContain("Tu as une séance commencée");
  await press("L'effacer et continuer");
  await shows("Date et score");
  expect(eyebrow()).toBe("Benchmark · Made up · Rx");
  await type("Temps", "9:05");
  await next();
  await press("Passer");
  await press("Enregistrer la séance");
  expect(((await onlySession()).part as ForTimePart).timeSeconds).toBe(545);
});
