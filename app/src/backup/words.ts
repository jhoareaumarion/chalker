import { timeZone } from "../clock";
import { frenchDay } from "../rules/french";
import { localTime } from "../rules/local-time";
import { moment } from "../site-copy/words";
import backupFr from "../texts/backup.fr.json";
import { reader } from "../texts/texts";
import type { Backing } from "./automatic";
import type { BackupProblem, Progress } from "./phone";

export const texts = reader(backupFr);

const DAY = 24 * 60 * 60 * 1000;

/** « 14 déc. 2026 ». */
const dayOf = (instant: string) => frenchDay(localTime(new Date(instant), timeZone()).day, "d MMM yyyy");

/** What the row of Profil says, and whether it warns. */
export function rowNote({ on, last, failed, running, late }: Backing): { note: string; warns: boolean } {
  if (!on) return { note: texts("Row.Off"), warns: false };
  if (failed === "signed-out") return { note: texts("Row.SignIn"), warns: late };
  if (failed === "no-key") return { note: texts("Row.NoKey"), warns: true };
  if (failed === "other-account") return { note: texts("Row.OtherAccount"), warns: true };
  if (failed === "other-phone") return { note: texts("Row.OtherPhone"), warns: true };
  if (!last) return { note: texts(running ? "Row.First" : "Row.None"), warns: late };
  return late
    ? { note: texts("Row.Late", dayOf(last.receivedAt)), warns: true }
    : { note: texts("Row.Last", moment(last.receivedAt)), warns: false };
}

/** « Aucune sauvegarde depuis le 14 déc. 2026 », on Accueil, and what it means. */
export function noticeText({ last }: Backing): { title: string; note: string } {
  return last
    ? { title: texts("Notice", dayOf(last.receivedAt)), note: texts("Only") }
    : { title: texts("Notice.None"), note: texts("Only.None") };
}

/** « Aucune depuis 9 jours », on the page of the backups. */
export function lateText({ last }: Backing, now = Date.now()): { title: string; note: string } {
  const advice = texts("Late.Note");
  if (!last) return { title: texts("Notice.None"), note: `${texts("Only.None")} ${advice}` };
  const days = Math.max(1, Math.floor((now - Date.parse(last.receivedAt)) / DAY));
  return { title: texts(days === 1 ? "Late.One" : "Late.Other", String(days)), note: `${texts("Only")} ${advice}` };
}

/** Those that pass without the athlete; the others are tried again too, and would only end in the same way. */
const passing: readonly string[] = ["offline", "unavailable", "cut", "no-room", "failed"];

/** Nothing is tried until the athlete does something, which the page offers. */
export const isPaused = (failed: BackupProblem | undefined) =>
  failed === "signed-out" || failed === "no-key" || failed === "other-account" || failed === "other-phone";

/** Why the last one was not made; null when there is nothing to say, or when the backups are paused. */
export function failureNote({ failed, last }: Backing): string | null {
  if (!failed || isPaused(failed)) return null;
  return [
    texts(`NotMade.${failed}`),
    last && texts("NotMade.There", moment(last.receivedAt)),
    passing.includes(failed) && texts("NotMade.Again"),
  ]
    .filter(Boolean)
    .join(" ");
}

/** « Effacer aussi les 9 déjà faites »; `count` is null when the homelab cannot be asked. */
export function eraseText(count: number | null): string {
  if (count === null) return texts("TurnOff.Erase");
  return count === 1 ? texts("TurnOff.Erase.One") : texts("TurnOff.Erase.Other", String(count));
}

/** In megabytes: one decimal when there are few, so that a small backup does not say 0. */
export function megabytes({ done, total }: Progress): { done: string; total: string } {
  const digits = total < 1e7 ? 1 : 0;
  const shown = (bytes: number) => (bytes / 1e6).toFixed(digits).replace(".", ",").replace(/,0$/, "");
  return { done: shown(done), total: total < 1e5 ? "0,1" : shown(total) };
}
