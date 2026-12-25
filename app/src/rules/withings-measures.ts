import {
  RECEIVED_VALUE_FAT_MASS,
  RECEIVED_VALUE_MUSCLE_MASS,
  RECEIVED_VALUE_WEIGHT,
  type ReceivedValue,
} from "./body-weight";
import { jsonList, jsonNumber, jsonObject, jsonText } from "./json-values";
import { localTime } from "./local-time";

// From an answer of Withings (« Measure - Getmeas ») to what body-weight.ts takes. The site has no such rule: Open
// Wearables reads Withings for it.

/** The numbers of Withings for what the logbook keeps: its « meastype ». */
const TYPES: ReadonlyMap<unknown, string> = new Map([
  [1, RECEIVED_VALUE_WEIGHT],
  [8, RECEIVED_VALUE_FAT_MASS],
  [76, RECEIVED_VALUE_MUSCLE_MASS],
]);

/** What to ask for: "1,8,76". */
export const WITHINGS_MEASURES_TYPES = [...TYPES.keys()].join();

/** Measured, where 2 is a goal of the person: its « category ». */
export const WITHINGS_MEASURES_REAL = 1;

/** One page of measures. */
export interface WithingsPage {
  readonly values: readonly ReceivedValue[];
  /** How many weigh-ins could not be read at all. */
  readonly unread: number;
  /** Where the next page starts; null when this one is the last. */
  readonly next: number | null;
  /** When Withings answered, in its seconds: what to ask from the next time. Null when it does not say. */
  readonly updatedAt: number | null;
}

/** The `body` of an answer; null when it is not one. `zone` is for an answer that names no time zone. */
export function withingsMeasuresRead(body: unknown, zone: string): WithingsPage | null {
  const page = jsonObject(body);
  const groups = jsonList(page?.measuregrps);
  if (page === null || groups === null) return null;
  const more = page.more === true || (count(page.more) ?? 0) > 0;
  const next = more ? count(page.offset) : null;
  if (more && next === null) return null; // there is more, and nothing says where
  const clock = zoneOf(page.timezone) ?? zone;
  let unread = 0;
  const values = groups.flatMap((item) => {
    const group = jsonObject(item);
    if (group !== null && group.category !== undefined && group.category !== WITHINGS_MEASURES_REAL) return [];
    const at = instant(count(group?.date), clock);
    const measures = jsonList(group?.measures);
    if (at === null || measures === null) {
      unread++;
      return [];
    }
    return measures.flatMap((given) => {
      const measure = jsonObject(given);
      const type = TYPES.get(measure?.type);
      const value = real(measure?.value, measure?.unit);
      return type === undefined || value === null ? [] : [{ at, type, value }];
    });
  });
  return { values, unread, next, updatedAt: count(page.updatetime) };
}

/** `value` × 10^`unit`: written and read as a number, since a multiplication would leave 60.001000000000005. */
function real(value: unknown, unit: unknown): number | null {
  const [digits, power] = [jsonNumber(value), jsonNumber(unit)];
  if (digits === null || !Number.isInteger(digits) || power === null || !Number.isInteger(power)) return null;
  return jsonNumber(Number(`${digits}e${power}`));
}

/** A whole number, 0 or more; the documentation shows some of them as numbers and as texts. */
function count(value: unknown): number | null {
  const text = jsonText(value);
  const number = text !== null && /^\d+$/.test(text) ? Number(text) : jsonNumber(value);
  return number !== null && Number.isSafeInteger(number) && number >= 0 ? number : null;
}

function zoneOf(value: unknown): string | null {
  const zone = jsonText(value);
  try {
    return zone && new Intl.DateTimeFormat("en", { timeZone: zone }) ? zone : null;
  } catch {
    return null;
  }
}

/** The last instant of the year 9999, in seconds: a day after it would not be written with four figures. */
const LAST = 253_402_214_400;

/** The instant with the time on the clock of a zone: "2026-12-04T00:42:10+01:00". */
function instant(unixSeconds: number | null, zone: string): string | null {
  if (unixSeconds === null || unixSeconds === 0 || unixSeconds > LAST) return null;
  const at = new Date(unixSeconds * 1000);
  const { day, time } = localTime(at, zone);
  const minutes = Math.trunc((Date.parse(`${day}T${time}Z`) - at.getTime()) / 60_000);
  const two = (n: number) => String(n).padStart(2, "0");
  const size = Math.abs(minutes);
  return `${day}T${time}${minutes < 0 ? "-" : "+"}${two(Math.trunc(size / 60))}:${two(size % 60)}`;
}
