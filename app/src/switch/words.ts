import { timeZone } from "../clock";
import type { Day } from "../rules/days";
import { Decimal } from "../rules/decimal";
import { frenchDay, frenchNumber } from "../rules/french";
import { localTime } from "../rules/local-time";
import type { Movements } from "../rules/movement";
import type { PartText } from "../rules/part-text";
import type { Session } from "../rules/session";
import { moment, sessionLine } from "../site-copy/words";
import switchFr from "../texts/switch.fr.json";
import { reader } from "../texts/texts";
import type { NewHere, NewThere } from "./compare";

export const texts = reader(switchFr);

type Key = Parameters<typeof texts>[0];

const whole = (n: number) => frenchNumber(Decimal.of(n), "N0");

/** « 1 séance », « 2 séances »: of a text that has the two, its number first. */
const counted = <Name extends string>(name: `${Name}.One` extends Key ? Name : never, n: number) =>
  texts(`${name}.${n === 1 ? "One" : "Other"}` as Key, whole(n));

/** « 11 févr. 2027 ». */
export const dayText = (day: Day) => frenchDay(day, "d MMM yyyy");
export const localDay = (instant: string): Day => localTime(new Date(instant), timeZone()).day;
export const dayOf = (instant: string) => dayText(localDay(instant));

/** « A, B et C ». */
const list = (parts: readonly string[]) =>
  parts.length < 2 ? parts.join("") : `${parts.slice(0, -1).join(", ")}${texts("And")}${parts.at(-1)}`;

const quantities = (sessions: number, records: number, others: number, drafts = 0) => [
  ...(sessions > 0 ? [counted("Session", sessions)] : []),
  ...(records > 0 ? [counted("Record", records)] : []),
  ...(others > 0 ? [counted("Entry", others)] : []),
  ...(drafts > 0 ? [counted("Draft", drafts)] : []),
];

/** « 3 séances et 1 record de plus ici. » */
export function hereText({ sessions, records, others, drafts }: NewHere): string {
  const parts = quantities(sessions, records, others, drafts);
  return parts.length > 0 ? texts("Choose.Here", list(parts)) : texts("Choose.OnlyHere");
}

/** « 1 séance de plus là-bas. » */
export function thereText({ sessions, records, others }: NewThere): string {
  const parts = quantities(sessions.length, records.length, others);
  return parts.length > 0 ? texts("Choose.There", list(parts)) : texts("Choose.OnlyThere");
}

/** How many entries are named one by one. */
const NAMED = 3;

/**
 * « À noter à nouveau dans l’appli : la séance du mar. 5 janv. 2027, Back squat. »: what keeping this phone leaves on the
 * site.
 */
export function againText({ sessions, records, others, movements }: NewThere, self: PartText): string {
  const named = [
    ...sessions
      .toSorted((a, b) => (a.performedOn < b.performedOn ? -1 : 1))
      .map((one) => {
        const line = sessionLine(one, movements, self).replace(" · ", ", ");
        return texts("Choose.TheSession", line.slice(0, 1).toLowerCase() + line.slice(1));
      }),
    ...records.map((one) => texts("Choose.TheRecord", movements.get(one.movementId)?.name ?? "")),
  ];
  const more = named.length - NAMED;
  const parts = [
    ...named.slice(0, NAMED),
    ...(more > 0 ? [texts("Choose.More", whole(more))] : []),
    ...(others > 0 ? [counted("Entry", others)] : []),
  ];
  return parts.length > 0 ? texts("Choose.NoteAgain", list(parts)) : "";
}

/** The same for two logbooks that never met: how many, and not which. */
export const leftText = ({ sessions, records, others }: NewThere) =>
  texts("Choose.Left", list(quantities(sessions.length, records.length, others)));

/** « Tes 3 séances et ton record notés dans l’appli seront effacés. », and all that taking the site undoes here. */
export function goesText({ sessions, records, others, drafts, deleted }: NewHere): string {
  const main =
    sessions > 0 && records > 0
      ? texts("Goes.Both", counted("Goes.Both.Session", sessions), counted("Goes.Both.Record", records))
      : sessions > 0
        ? counted("Goes.Session", sessions)
        : records > 0
          ? counted("Goes.Record", records)
          : null;
  return [
    main,
    others > 0 && counted("Goes.Entry", others),
    drafts > 0 && counted("Goes.Draft", drafts),
    deleted > 0 && counted("Goes.Deleted", deleted),
  ]
    .filter(Boolean)
    .join(" ");
}

/** « Mer. 13 janv. 2027 » and « Force »: a session to note again. */
export function sessionRow(session: Session, movements: Movements, self: PartText): { day: string; parts: string } {
  const [day = "", ...parts] = sessionLine(session, movements, self).split(" · ");
  return { day, parts: parts.join(" · ") };
}

/** Since when, for the question; null for a logbook that never came from the site. */
export const sinceText = (base: string | null) =>
  base === null ? texts("Choose.Both") : texts("Choose.Since", dayOf(base));

/** « 214 séances, tout correspond ». */
export const checkedText = (kept: "site" | "phone", sessions: number) =>
  kept === "phone" ? texts("Confirm.Copy.Phone") : counted("Confirm.Copy", sessions);

/** « Quelque chose y a été noté après 18:04. »: with the day when it is not today. */
export function changedText(copiedAt: string, now = new Date()): string {
  const [at, today] = [localTime(new Date(copiedAt), timeZone()), localTime(now, timeZone())];
  return at.day === today.day ? texts("Changed.Time", at.time.slice(0, 5)) : texts("Changed.Day", moment(copiedAt));
}

/** What the athlete noted here and that is not on the site, once the switch was undone. */
export function undoneText(count: number, since: string | null): string {
  if (count === 0) return texts("Undone.None");
  if (since === null) return count === 1 ? texts("Undone.All.One") : texts("Undone.All.Other", "", whole(count));
  return count === 1 ? texts("Undone.One", dayOf(since)) : texts("Undone.Other", dayOf(since), whole(count));
}
