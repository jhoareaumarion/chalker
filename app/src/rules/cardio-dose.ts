import { roundAwayFromZero } from "./round";
import { WORKOUT_ZONES } from "./workout";

// CardioDose.cs: Edwards' TRIMP, the minutes in each heart rate zone times its number, summed. Never stored.

/** The whole minutes in each zone, zone 1 first: the figures shown, and the ones multiplied. Null without the five. */
export function cardioDoseZoneMinutes(zoneSeconds: readonly number[] | null): readonly number[] | null {
  if (zoneSeconds?.length !== WORKOUT_ZONES || zoneSeconds.some((seconds) => seconds < 0)) return null;
  return zoneSeconds.map((seconds) => roundAwayFromZero(seconds / 60));
}

/** The dose; null without the five zones. */
export const cardioDoseOf = (zoneSeconds: readonly number[] | null): number | null =>
  cardioDoseZoneMinutes(zoneSeconds)?.reduce((sum, minutes, i) => sum + minutes * (i + 1), 0) ?? null;
