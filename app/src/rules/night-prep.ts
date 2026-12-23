import { NIGHT_BANDS_RECOVER_SD, type NightBand, type NightReading } from "./night-bands";
import { roundToEven } from "./round";
import { gapText } from "./trend-charts";
import type { HoursMinutes } from "./trend-queries";

// Pages/Sessions/_Prep.cshtml: what the card before a session says of the nights. Keys, not sentences: the texts are the
// ones of the site, and there is no other conclusion than these.

/** Where the recent nights are against the usual ones. */
export type NightPrepPlace = "far" | "below" | "within" | "above";

export const nightPrepPlace = ({ value, low, high, deviations }: NightBand): NightPrepPlace => {
  if (deviations < -NIGHT_BANDS_RECOVER_SD) return "far";
  return value < low ? "below" : value > high ? "above" : "within";
};

/** A measure of the card, the one that decides first. `isDown` when it weighs in the suggestion. */
export type NightPrepFinding =
  | { readonly measure: "rmssd"; readonly isDown: boolean; readonly place: NightPrepPlace }
  | { readonly measure: "sleep"; readonly isDown: boolean; readonly place: "short" | "within" };

export function nightPrepFindings({ rmssd, sleep, suggestion }: NightReading): readonly NightPrepFinding[] {
  const place = nightPrepPlace(rmssd);
  const nights: NightPrepFinding = { measure: "rmssd", isDown: place === "far" || place === "below", place };
  if (!sleep) return [nights];
  const last: NightPrepFinding = {
    measure: "sleep",
    // A short night does not weigh in "recover": the RMSSD alone decides it.
    isDown: sleep.isShort && (suggestion === "lighten" || suggestion === "lightenWod"),
    place: sleep.isShort ? "short" : "within",
  };
  return suggestion === "lightenWod" ? [last, nights] : [nights, last];
}

/** The main reason, under the title of the card. */
export type NightPrepReason =
  | "recover"
  | "lighten"
  | "lightenShort"
  | "lightenWod"
  | "noneAbove"
  | "noneWithin"
  | "noneAboveNoSleep"
  | "noneWithinNoSleep";

export function nightPrepReason({ rmssd, sleep, suggestion }: NightReading): NightPrepReason {
  if (suggestion === "lighten" && sleep?.isShort) return "lightenShort";
  if (suggestion !== "none") return suggestion;
  const place = rmssd.value > rmssd.high ? "noneAbove" : "noneWithin";
  return sleep ? place : `${place}NoSleep`;
}

/** The gap as the card writes it. It rounds a half to the even number, where the trends round it up. */
export const nightPrepGap = (gap: number): string => gapText(roundToEven(gap * 100));

/** The milliseconds as the card writes them, a half to the even number. */
export const nightPrepMs = (value: number): number => roundToEven(value);

/** Down to the whole minute, where the trends round to the nearest. */
export const nightPrepHours = (seconds: number): HoursMinutes => ({
  hours: Math.trunc(seconds / 3600),
  minutes: Math.trunc((seconds % 3600) / 60),
});

/** A time in minutes from noon, as `NightSpan` has it, on the clock. */
export const nightPrepClock = (fromNoon: number): HoursMinutes => {
  const minutes = (fromNoon + 720) % 1440;
  return { hours: Math.trunc(minutes / 60), minutes: minutes % 60 };
};
