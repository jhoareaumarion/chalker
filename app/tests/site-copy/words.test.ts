import { expect, it } from "vitest";
import { catalogues } from "../../src/catalogues";
import type { Session, SessionPart } from "../../src/rules/session";
import {
  checkText,
  differenceLines,
  differenceText,
  differenceTitle,
  eraseText,
  failureText,
  figureLines,
  freshText,
  importText,
  moment,
  sessionLine,
} from "../../src/site-copy/words";
import type { CopyDifference, CopyFigures } from "../../src/storage/tables";
import { partTexts, skillsetName } from "../../src/texts/texts";
import { exported } from "./made-up-site";

/** The narrow and wide spaces that do not break, as plain ones: easier to read here. */
const plain = (text: string) => text.replaceAll(/[\u00a0\u202f]/g, " ");

const pr: CopyDifference = {
  area: "prs",
  site: "28",
  here: "27",
  unit: null,
  missing: ["Front squat, 3RM"],
  changed: [],
};
const loads: CopyDifference = {
  area: "loads",
  site: "1184320.5",
  here: "1184000",
  unit: "kg",
  missing: [],
  changed: [],
};
const figures: CopyFigures = {
  sessions: 1312,
  records: 0,
  prs: 28,
  skills: 1,
  totalKg: "1184320.5",
  addedMovements: 0,
  watch: 0,
};

it("a difference is named by what is missing, in the words of the mockup", () => {
  expect(plain(differenceTitle([pr]))).toBe("Ton carnet est copié, avec une différence");
  expect(plain(differenceText([pr]))).toBe("Il manque un PR ici. Tout le reste correspond.");
  expect(plain(checkText([pr]))).toBe("1 différence : PRs");
  expect(differenceLines(pr)).toEqual([
    { term: "Sur le site", value: "28" },
    { term: "Ici", value: "27" },
    { term: "Manquant", value: "Front squat, 3RM" },
  ]);
  expect(plain(differenceTitle([pr, loads]))).toBe("Ton carnet est copié, avec 2 différences");
  expect(plain(checkText([pr, loads]))).toBe("2 différences : PRs, Charges");
  expect(differenceLines(loads).map(({ value }) => plain(value))).toEqual(["1 184 320,5 kg", "1 184 000 kg"]);
  // Nothing is missing: the figures are not the same, no more is known.
  expect(plain(differenceText([loads]))).toMatch(/^Les chiffres ne sont pas les mêmes ici\./);
  expect(
    plain(differenceText([{ ...pr, site: "28", here: "28", missing: [], changed: ["Front squat, 3RM"] }])),
  ).toMatch(/^Les chiffres/);
});

it("a figure at 0 has no line", () => {
  expect(figureLines(figures, ["sessions", "records", "prs", "watch"]).map(({ value }) => plain(value))).toEqual([
    "1 312",
    "28",
  ]);
});

it("a new copy says what it brings", () => {
  const with_ = (sessions: number) => ({ ...figures, sessions });
  expect(freshText(with_(5), with_(4))).toBe("1 séance de plus. Tout correspond au site.");
  expect(freshText(with_(4), with_(6))).toBe("2 séances de moins. Tout correspond au site.");
  expect(freshText(with_(4), with_(4))).toBe("Tout correspond au site.");
});

it("what would be erased is counted", () => {
  const title = (sessions: number, others: number) =>
    eraseText({ sessions, others, drafts: 0, run: false }, "Since").title;
  expect(title(1, 0)).toBe("1 séance sera effacée");
  expect(title(2, 0)).toBe("2 séances seront effacées");
  expect(title(0, 1)).toBe("1 saisie sera effacée");
  expect(title(0, 3)).toBe("3 saisies seront effacées");
  expect(title(1, 1)).toBe("1 séance et 1 autre saisie seront effacées");
  expect(title(2, 3)).toBe("2 séances et 3 autres saisies seront effacées");
  expect(eraseText({ sessions: 2, others: 0, drafts: 0, run: false }, "Since").note).toBe(
    "Tu les as notées dans l’appli depuis la dernière copie. Elles ne sont pas sur le site.",
  );
  expect(eraseText({ sessions: 1, others: 0, drafts: 0, run: false }, "Here").note).toBe(
    "Tu l’as notée dans l’appli. Elle n’est pas sur le site.",
  );
  expect(eraseText({ sessions: 0, others: 0, drafts: 1, run: false }, "Since")).toEqual({
    title: "Une séance en cours de saisie sera effacée",
    note: "Elle n’est pas encore enregistrée.",
  });
  expect(eraseText({ sessions: 1, others: 0, drafts: 1, run: false }, "Here")).toEqual({
    title: "1 séance sera effacée",
    note: "Tu l’as notée dans l’appli. Elle n’est pas sur le site. Une séance en cours de saisie sera effacée.",
  });
  const run = "La progression de la séance que tu as commencée sera effacée";
  expect(eraseText({ sessions: 0, others: 0, drafts: 0, run: true }, "Since")).toEqual({
    title: run,
    note: "Elle n’est pas encore enregistrée.",
  });
  expect(eraseText({ sessions: 0, others: 0, drafts: 1, run: true }, "Since")).toEqual({
    title: "Une séance en cours de saisie sera effacée",
    note: `Elle n’est pas encore enregistrée. ${run}.`,
  });
});

it("an import says what goes, then what comes back", () => {
  const none = { sessions: 0, others: 0, drafts: 0, run: false, deletedSessions: 0, deletedOthers: 0, received: false };
  expect(importText({ ...none, sessions: 2, deletedSessions: 1, received: true }, "Since")).toEqual({
    title: "2 séances seront effacées",
    note:
      "Tu les as notées dans l’appli depuis la dernière copie. Elles ne sont pas sur le site. " +
      "1 séance supprimée dans l’appli reviendra. Des données reçues de tes applis seront effacées.",
  });
  expect(importText({ ...none, deletedSessions: 2, deletedOthers: 1 }, "Since")).toEqual({
    title: "2 séances supprimées dans l’appli reviendront",
    note: "Tu pourras les supprimer à nouveau après l’import. 1 saisie supprimée dans l’appli reviendra.",
  });
  expect(importText({ ...none, received: true }, "Since")).toEqual({
    title: "Des données reçues de tes applis seront effacées",
    note: "Des nuits, entraînements ou pesées sont arrivés dans l’appli, ou tu les as associés à une séance.",
  });
});

it("a failure says what came and what it takes", () => {
  const failure = { at: "failed", done: 3_100_000, total: 8_000_000 } as const;
  expect(plain(failureText({ ...failure, problem: "network" }).note ?? "")).toBe("3 Mo reçus sur 8.");
  expect(failureText({ ...failure, done: 0, total: 0, problem: "network" }).note).toBe(null);
  expect(plain(failureText({ ...failure, problem: "full" }).note ?? "")).toBe("Il faut 30 Mo libres sur ce téléphone.");
});

it("the moment of a copy is on the clock of the phone", () => {
  const at = new Date(2026, 11, 23, 18, 4);
  expect(moment(at.toISOString())).toBe("23 déc. 2026 à 18:04");
});

it("the last session is named by its lifts and its blocks", () => {
  const { sessions } = exported();
  const all = catalogues.movements.all;
  const self = { ...catalogues, text: partTexts, skillsetName, warmupEnabled: true };
  const [first] = sessions as Session[];
  if (!first) throw new Error("no session");
  const movements = new Map(all.map((m) => [m.name, m])) as never;
  const amrap = first.parts.find((part) => part.type === "amrap") as SessionPart;
  const rest = first.parts.find((part) => part.type === "rest") as SessionPart;
  const line = (parts: SessionPart[]) =>
    plain(sessionLine({ ...first, performedOn: "2026-12-19", parts }, movements, self));
  expect(line([])).toBe("Sam. 19 déc. 2026");
  expect(line([rest])).toBe("Sam. 19 déc. 2026");
  expect(line([amrap])).toMatch(/^Sam\. 19 déc\. 2026 · AMRAP/);
});
