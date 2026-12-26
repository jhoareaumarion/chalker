import { Decimal } from "../rules/decimal";
import { frenchDay, frenchNumber } from "../rules/french";
import type { Movements } from "../rules/movement";
import { type PartText, partTextLiftName, partTextTitle } from "../rules/part-text";
import { type Session, strengthPartLiftIds } from "../rules/session";
import { sessionDateHeading } from "../rules/session-date";
import type { CopyDifference, CopyFigures } from "../storage/tables";
import siteCopyFr from "../texts/siteCopy.fr.json";
import { reader } from "../texts/texts";
import type { Entries, Erased } from "./check";
import type { CopyState } from "./copying";
import { megabytes } from "./copying";

export const texts = reader(siteCopyFr);

type Key = Parameters<typeof texts>[0];

/** « 1 séance », « 2 séances »: of a text that has the two, its number first. */
const counted = <Name extends string>(name: `${Name}.One` extends Key ? Name : never, n: number, ...more: string[]) =>
  texts(`${name}.${n === 1 ? "One" : "Other"}` as Key, whole(n), ...more);

const whole = (n: number) => frenchNumber(Decimal.of(n), "N0");

const twoDigits = (n: number) => String(n).padStart(2, "0");

/** « 23 déc. 2026 à 18:04 », on the clock of the phone. */
export function moment(instant: string): string {
  const at = new Date(instant);
  const day = `${at.getFullYear()}-${twoDigits(at.getMonth() + 1)}-${twoDigits(at.getDate())}`;
  return texts("Moment", frenchDay(day, "d MMM yyyy"), `${twoDigits(at.getHours())}:${twoDigits(at.getMinutes())}`);
}

/** What was found, line by line; one at 0 is not shown. */
export function figureLines(figures: CopyFigures, names: readonly (keyof CopyFigures)[]) {
  return names.flatMap((name) => {
    const value = figures[name];
    if (Number(value) === 0) return [];
    const shown = typeof value === "number" ? whole(value) : kilograms(value);
    return [{ term: texts(`Figure.${name}`), value: shown }];
  });
}

const kilograms = (value: string) => texts("Kilograms", frenchNumber(Decimal.of(value), "#,0.##"));

/** « Sam. 19 déc. 2026 · Back squat, AMRAP 12′ »: a Force part by its lifts, and no rest. */
export function sessionLine(session: Session, movements: Movements, self: PartText): string {
  const parts = session.parts
    .toSorted((a, b) => a.position - b.position)
    .flatMap((part) => {
      if (part.type === "rest") return [];
      const lifts = part.type === "strength" ? strengthPartLiftIds(part) : [];
      return lifts.length > 0 ? lifts.map((id) => partTextLiftName(movements, id)) : [partTextTitle(self, part)];
    });
  return [sessionDateHeading(session.performedOn, "ddd d MMM yyyy"), parts.join(", ")].filter(Boolean).join(" · ");
}

export const differenceTitle = (differences: readonly CopyDifference[]) => counted("Differs", differences.length);
export const differencePoints = (differences: readonly CopyDifference[]) =>
  counted("Differs.Points", differences.length);

/** « Il manque un PR ici. Tout le reste correspond. » */
export function differenceText(differences: readonly CopyDifference[]): string {
  const [first, ...others] = differences;
  if (!first || others.length > 0) return `${texts("Differs.Several")} ${texts("Differs.Rest")}`;
  return `${lacking(first)} ${texts("Differs.Rest")}`;
}

function lacking({ area, site, here, missing, changed }: CopyDifference): string {
  const named = area === "prs" || area === "skills";
  if (named || area === "sessions" || area === "records") {
    const lost = named ? missing.length : Number(site) - Number(here);
    if (lost > 0 && changed.length === 0) return counted(`Lacks.${area}`, lost);
  }
  return texts("Differs.Figures");
}

/** « Sur le site », « Ici », then what is missing or not the same, when the site names it. */
export function differenceLines({ site, here, unit, missing, changed }: CopyDifference) {
  const shown = (value: string) => (unit === "kg" ? kilograms(value) : frenchNumber(Decimal.of(value), "#,0.##"));
  return [
    { term: texts("Site"), value: shown(site) },
    { term: texts("Here"), value: shown(here) },
    ...missing.map((name, at) => ({ term: at === 0 ? texts("Missing") : "", value: name })),
    ...changed.map((name, at) => ({ term: at === 0 ? texts("Changed") : "", value: name })),
  ];
}

/** « Tout correspond », « 1 différence : PRs ». */
export function checkText(differences: readonly CopyDifference[]): string {
  if (differences.length === 0) return texts("Copy.Same");
  const areas = differences.map(({ area }) => texts(`Area.${area}`)).join(", ");
  return differences.length === 1
    ? texts("Copy.Differs.One", areas)
    : texts("Copy.Differs.Other", whole(differences.length), areas);
}

/** « 1 séance de plus. Tout correspond au site. »: a copy beside the one it replaced. */
export function freshText(now: CopyFigures, former: CopyFigures): string {
  const more = now.sessions - former.sessions;
  const change = more > 0 ? [counted("Fresh.More", more)] : more < 0 ? [counted("Fresh.Less", -more)] : [];
  return [...change, texts("Fresh.Same")].join(" ");
}

type Failure = Extract<CopyState, { at: "failed" }>;

/** Why it failed, and what to do about it. */
export function failureText(failure: Failure): { readonly title: string; readonly note: string | null } {
  const { problem, done, total } = failure;
  const title = texts(`Failed.${problem}`);
  if (problem === "network") {
    const received = megabytes(failure);
    return {
      title,
      note: done === 0 ? null : texts("Failed.network.Received", String(received.done), String(received.total)),
    };
  }
  if (problem === "full") {
    // Aside, then in place, and what SQLite keeps meanwhile to undo it.
    const needed = Math.max(1, Math.ceil((total * 3) / 1e7)) * 10;
    return { title, note: texts("Failed.full.Note", String(needed)) };
  }
  return { title, note: texts(`Failed.${problem}.Note`) };
}

/** « 2 séances seront effacées », and what does not have them: the site since a copy, the site, or a backup. A session being typed or done is told apart: it is not saved. */
export function eraseText(
  { sessions, others, drafts, run }: Entries,
  from: "Since" | "Here" | "Backup",
): { title: string; note: string } {
  const all = sessions + others;
  const unsaved = [...(drafts > 0 ? [counted("Erase.Draft", drafts)] : []), ...(run ? [texts("Erase.Run")] : [])];
  if (all === 0) {
    const [first = "", ...more] = unsaved;
    return {
      title: first,
      note: [counted("Erase.Draft.Note", Math.max(1, drafts)), ...more.map((one) => `${one}.`)].join(" "),
    };
  }
  const only = sessions > 0 ? counted("Erase.Sessions", sessions) : counted("Erase.Entries", others);
  const theirs = sessions === 1 ? texts("Erase.Session") : texts("Erase.Sessions", whole(sessions));
  const both = others === 1 ? texts("Erase.Both.One", theirs) : texts("Erase.Both.Other", theirs, whole(others));
  const note = counted(`Erase.${from}`, all);
  return {
    title: sessions > 0 && others > 0 ? both : only,
    note: [note, ...unsaved.map((one) => `${one}.`)].join(" "),
  };
}

/** What an import takes away: what is erased, then what comes back, then what came from other applications. */
export function importText(erased: Erased, from: "Since" | "Here"): { title: string; note: string } {
  const { sessions, others, drafts, run, deletedSessions, deletedOthers, received } = erased;
  const entries = sessions + others + drafts > 0 || run ? eraseText(erased, from) : null;
  const back = [
    ...(deletedSessions > 0 ? [counted("Back.Sessions", deletedSessions)] : []),
    ...(deletedOthers > 0 ? [counted("Back.Entries", deletedOthers)] : []),
  ];
  const more = [...back, ...(received ? [texts("Erase.Received")] : [])];
  const [first = "", ...rest] = entries ? [entries.title, ...more] : more;
  const why = entries?.note ?? texts(back.length > 0 ? "Back.Note" : "Erase.Received.Note");
  return { title: first, note: [why, ...rest.map((one) => `${one}.`)].join(" ") };
}
