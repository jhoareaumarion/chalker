import { timeZone } from "../../clock";
import type { Brand, Withdrawal } from "../../connections/connections";
import garminLogo from "../../connections/logos/garmin.png";
import peppyLogo from "../../connections/logos/peppy.png";
import polarLogo from "../../connections/logos/polar.png";
import withingsLogo from "../../connections/logos/withings.png";
import type { Counts, Ended } from "../../readings/automatic";
import { addDays, type Day, dayNumber } from "../../rules/days";
import { frenchDay } from "../../rules/french";
import { localTime } from "../../rules/local-time";
import type { MissedDays } from "../../rules/reading-limit";
import connectionsFr from "../../texts/connections.fr.json";
import { reader } from "../../texts/texts";

export const texts = reader(connectionsFr);
type Key = Parameters<typeof texts>[0];

/** What differs from one brand to another: no screen tests its name (« What differs » of connecter-appli-ecrans.html). */
interface BrandWords {
  readonly name: string;
  readonly logo: string;
  /** What it sends, in the order it is told. */
  readonly counts: readonly (keyof Counts)[];
  /** The athlete says with what the heart rate is measured. */
  readonly sensor: boolean;
}

export const brandWords: Readonly<Record<Brand, BrandWords>> = {
  polar: { name: "Polar", logo: polarLogo, counts: ["nights", "workouts"], sensor: true },
  withings: { name: "Withings", logo: withingsLogo, counts: ["weighIns"], sensor: false },
};

/** A text of a brand alone, « polar.First ». What Withings has none of never happens to it: it loses nothing. */
export const brandText = (brand: Brand, name: OwnText, ...slots: string[]) =>
  texts(`${brand}.${name}` as Key, ...slots);
type OwnText = Key extends infer K ? (K extends `polar.${infer Name}` ? Name : never) : never;

/** The applications of the catalogue, by name; those without a `brand` are not there yet. */
export const catalogue: readonly { readonly key: string; readonly brand?: Brand; readonly logo?: string }[] = [
  { key: "Garmin", logo: garminLogo },
  { key: "GoogleFit" },
  { key: "Peppy", logo: peppyLogo },
  { key: "Polar", brand: "polar", logo: polarLogo },
  { key: "SamsungHealth" },
  { key: "Strava" },
  { key: "Withings", brand: "withings", logo: withingsLogo },
];

// The words of the counts.

const ONE = { nights: "Night", workouts: "Workout", weighIns: "WeighIn" } as const;

const total = (counts: Counts) => counts.nights + counts.workouts + counts.weighIns;

/** « 2 nuits et 1 entraînement reçus »; null when nothing came. */
export function receivedText(brand: Brand, counts: Counts): string | null {
  const names = brandWords[brand].counts.filter((name) => counts[name] > 0);
  if (names.length === 0) return null;
  const parts = names.map((name) => texts(`${ONE[name]}.${counts[name] > 1 ? "Other" : "One"}`, String(counts[name])));
  return texts(`Received.${gender(counts)}.${total(counts) > 1 ? "Other" : "One"}`, parts.join(texts("And")));
}

const gender = ({ workouts }: Counts) => (workouts > 0 ? "m" : "f");

/** « elles sont gardées », of what came before a cut. */
export const keptText = (counts: Counts) => texts(`Kept.${gender(counts)}.${total(counts) > 1 ? "Other" : "One"}`);

/** What the page of a brand says once a reading has gone to its end; null when its date is enough. */
export function endedText(brand: Brand, ended: Ended): { title: string; note: string } | null {
  if (ended.cut !== null || ended.occasion === "usual") return null;
  const { name } = brandWords[brand];
  const received = receivedText(brand, ended);
  const sentence = received ? [`${received}.`] : [];
  switch (ended.occasion) {
    case "first":
      // « Tes entraînements arriveront à partir de maintenant », unless some have come: the athlete was known at Polar.
      if (ended.workouts === 0) sentence.push(brandText(brand, "Coming"));
      return { title: texts("Connected.Title", name), note: sentence.join(" ") };
    case "again":
      return {
        title: texts("Again.Title", name),
        note: received ? [...sentence, texts("Again.NoDouble")].join(" ") : texts("Again.Nothing"),
      };
    case "inTime":
      return { title: texts("InTime"), note: [...sentence, texts("InTime.Note")].join(" ") };
  }
}

/** After a disconnection, on Profil. */
export function leftText(brand: Brand, withdrawal: Withdrawal): { title: string; text: string } {
  const { name } = brandWords[brand];
  const access = withdrawal === "by-hand" ? brandText(brand, "ByHand") : brandText(brand, `Withdrawal.${withdrawal}`);
  return { title: texts("Left.Title", name), text: `${brandText(brand, "Stay")} ${access}` };
}

// The days.

export const localOf = (instant: string) => localTime(new Date(instant), timeZone());

/** « 16 déc. 2026 ». */
export const shortDay = (day: Day) => frenchDay(day, "d MMM yyyy");

/** « Dernière synchro aujourd’hui à 07:58 ». */
export function lastText(readAt: string, today: Day): string {
  const { day, time } = localOf(readAt);
  const at = time.slice(0, 5);
  if (day === today) return texts("Last.Today", at);
  return day === addDays(today, -1) ? texts("Last.Yesterday", at) : texts("Last.On", shortDay(day), at);
}

/** « Synchro à 07:58 », on the row of Profil. */
export function rowText(readAt: string | null, today: Day): string {
  if (readAt === null) return texts("Row.Waiting");
  const { day, time } = localOf(readAt);
  if (day === today) return texts("Row.Today", time.slice(0, 5));
  if (day === addDays(today, -1)) return texts("Row.Yesterday");
  return texts("Row.On", frenchDay(day, day.slice(0, 4) === today.slice(0, 4) ? "d MMM" : "d MMM yyyy"));
}

/** « du 3 au 27 nov. 2026 », without what the two days share. */
export function rangeText({ from, to }: MissedDays): string {
  if (from === to) return texts("Range.One", shortDay(to));
  const format =
    from.slice(0, 7) === to.slice(0, 7) ? "%d" : from.slice(0, 4) === to.slice(0, 4) ? "d MMM" : "d MMM yyyy";
  return texts("Range", frenchDay(from, format), shortDay(to));
}

/** « Chalker n’a rien reçu pendant 7 semaines… ». `keptDays`: how long the brand keeps what it measured. */
export function missedText(brand: Brand, missed: MissedDays, keptDays: number): string {
  const kept = keptDays / 7;
  // The last missed day is the one that the brand had just let go of.
  const weeks = Math.floor((dayNumber(missed.to) + keptDays - dayNumber(missed.from)) / 7);
  const long = weeks > kept ? texts("Missed.Weeks", String(weeks)) : texts("Missed.Weeks.Over", String(kept));
  return brandText(brand, "Missed", long, String(kept), rangeText(missed));
}
