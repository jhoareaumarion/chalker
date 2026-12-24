import { renderToStaticMarkup } from "react-dom/server";
import { describe, expect, it } from "vitest";
import { Decimal } from "../../src/rules/decimal";
import { AttemptsView } from "../../src/screens/prs/AttemptsView";
import { LiftListView } from "../../src/screens/prs/LiftListView";
import { LiftView } from "../../src/screens/prs/LiftView";
import { PrBoardView } from "../../src/screens/prs/PrBoardView";
import { ProgressView } from "../../src/screens/prs/ProgressView";
import { record } from "../comparison/made-up";

/** What is read, without the marks: a text that is hidden from a screen reader or from the eye included. */
const read = (markup: string) =>
  markup
    .replace(/<[^>]+>/g, " ")
    .replaceAll("&#x27;", "'")
    .replace(/\s+/g, " ")
    .trim();

const source = { sessionId: "s1", part: "forTime", reps: 5, loadKg: Decimal.of("95"), on: "2026-12-21" } as const;
const attempt = { reps: 1, prKg: Decimal.of("105"), estimateKg: Decimal.of("110"), source };
const pr = record("Back squat", 1, "105", "2026-11-14");

describe("the board", () => {
  it("says each record with its date, the estimate and where it comes from", () => {
    const markup = renderToStaticMarkup(
      <PrBoardView
        showsProgress
        groups={[
          {
            family: "squat",
            rows: [{ liftId: "l1", name: "Back squat", prs: [pr, null, null], attempts: [attempt], source }],
          },
        ]}
      />,
    );

    expect(read(markup)).toContain("Squat Back squat 1RM 105 kg 14/11/2026 ≈ Estimé 110 kg 3RM - aucun record");
    expect(read(markup)).toContain("≈ D’après 5 × 95 kg, For Time du 21 déc.");
    expect(markup).toContain('href="#/lifts/l1"');
    expect(markup).toContain('href="#/prs/progress"');
  });

  it("says what fills it while there is no record, and has no tab « Progrès » when the weight is hidden", () => {
    const markup = renderToStaticMarkup(<PrBoardView showsProgress={false} groups={[]} />);

    expect(read(markup)).toContain("Aucun max enregistré");
    expect(markup).not.toContain("#/prs/progress");
  });
});

it("says the gain of each PR to attempt, and links to the session it comes from", () => {
  const markup = renderToStaticMarkup(
    <AttemptsView
      cards={[{ liftId: "l1", name: "Back squat", attempts: [attempt], best: attempt, source, planned: null }]}
      retests={[{ liftId: "l2", name: "Deadlift", reps: 3, loadKg: Decimal.of("140"), months: 5 }]}
    />,
  );

  expect(read(markup)).toContain("1RM PR actuel 105 kg → , possible ≈ Estimé 110 kg +5 %");
  expect(read(markup)).toContain("3RM · 140 kg Il y a 5 mois, travaillé depuis.");
  expect(markup).toContain('href="#/sessions/s1"');
  expect(markup).not.toContain("<button");
});

it("reads the page of a lift, its chart in words", () => {
  const history = {
    record: { ...pr, note: "Sans ceinture.", sessionId: "s2" },
    isCurrentPr: true,
    isPastPr: false,
    gain: Decimal.of("5"),
    weightKg: Decimal.of("84.5"),
    ratio: Decimal.of("1.24"),
    isBestRatio: false,
  };
  const markup = renderToStaticMarkup(
    <LiftView
      repsHref={(reps) => `#/lifts/l1/${reps}`}
      page={{
        liftId: "l1",
        name: "Back squat",
        muscles: { principal: ["quads", "glutes"], secondary: [], support: ["abs"] },
        reps: 1,
        history: [history],
        attempt,
        curve: [
          { day: "2026-11-13", kg: Decimal.of("84") },
          { day: "2026-11-14", kg: Decimal.of("85") },
        ],
        points: [{ day: "2026-11-14", kg: Decimal.of("84.5"), loadKg: Decimal.of("105") }],
        withoutWeight: ["2025-01-02", "2025-02-03", "2025-03-04"],
      }}
    />,
  );

  const words = read(markup);
  expect(words).toContain("Principaux Quadriceps, fessiers En soutien Abdominaux");
  expect(words).toContain("PR actuel : 105 kg, le 14 nov. 2026");
  expect(words).toContain("D’après 5 × 95 kg au For Time du 21 déc. , compté comme 5 répétitions au plus");
  expect(words).toContain(
    "105 kg PR actuel +5 kg 14 nov. 2026 1,24 × ton poids (84,5 kg) Sans ceinture. Voir la séance",
  );
  expect(words).toContain("Les records du 2 janv. 2025, 3 févr. 2025 et 4 mars 2025 n'ont pas de pesée");
  expect(markup).toMatch(
    /role="img" aria-label="Ton poids, moyenne sur 7 jours, du 13 nov\. 2026 au 14 nov\. 2026\s: de 84,0 à 85,0 kg\./,
  );
  expect(markup).toContain("<title>105 kg, le 14 nov. 2026</title>");
});

it("ends the sentence of a PR to attempt with one full stop, after an abbreviated month too", () => {
  const said = (on: string) =>
    read(
      renderToStaticMarkup(
        <LiftView
          repsHref={(reps) => `#/lifts/l1/${reps}`}
          page={{
            liftId: "l1",
            name: "Back squat",
            muscles: null,
            reps: 1,
            history: [
              {
                record: pr,
                isCurrentPr: true,
                isPastPr: false,
                gain: null,
                weightKg: null,
                ratio: null,
                isBestRatio: false,
              },
            ],
            attempt: { ...attempt, source: { ...source, part: "force", on } },
            curve: [],
            points: [],
            withoutWeight: [],
          }}
        />,
      ),
    );

  expect(said("2026-12-14")).toContain("Force du 14 déc. Une estimation");
  expect(said("2026-05-14")).toContain("Force du 14 mai . Une estimation");
});

it("says that a rep count has no record", () => {
  const markup = renderToStaticMarkup(
    <LiftView
      repsHref={(reps) => `#/lifts/l1/${reps}`}
      page={{
        liftId: "l1",
        name: "Back squat",
        muscles: null,
        reps: 3,
        history: [],
        attempt: null,
        curve: [],
        points: [],
        withoutWeight: [],
      }}
    />,
  );

  expect(read(markup)).toContain("Aucun record en 3RM pour ce lift.");
});

it("counts the lifts that a filter keeps", () => {
  const nothing = () => {};
  const markup = renderToStaticMarkup(
    <LiftListView query="zz" onQuery={nothing} showsProgress={false} list={{ total: 24, filter: "zz", lifts: [] }} />,
  );

  expect(read(markup)).toContain("0 lift sur 24.");
  expect(read(markup)).toContain("Aucun lift du catalogue ne contient « zz ».");
});

it("lists the ratios of « Progrès » under each lift", () => {
  const markup = renderToStaticMarkup(
    <ProgressView
      cards={[
        {
          movementId: "l1",
          name: "Back squat",
          series: [{ reps: 1, lines: [{ record: pr, weightKg: Decimal.of("84.5"), ratio: Decimal.of("1.24") }] }],
        },
      ]}
      days={[{ day: "2026-11-14", kg: Decimal.of("84.5") }]}
      curve={[{ day: "2026-11-14", kg: Decimal.of("84.5") }]}
    />,
  );

  expect(read(markup)).toContain("Back squat 1RM 14 nov. 2026 · 105 kg 1,24 × ton poids (84,5 kg)");
  expect(markup).toContain("de 84,5 à 84,5 kg, entre 84,5 et 84,5 kg");
});
