import { timeZone, useToday } from "../../clock";
import { type Brand, type ConnectionState, connections } from "../../connections/connections";
import { useData } from "../../data/useData";
import { BRANDS, type BrandRun } from "../../readings/automatic";
import { readings } from "../../readings/automatically";
import { addDays, type Day, dayNumber } from "../../rules/days";
import { type MissedDays, type ReadingLimit, readingLimit } from "../../rules/reading-limit";
import type { Database } from "../../storage/database";
import { type BrandReading, brandReadings } from "../../storage/tables";
import { useStore } from "../../store";
import { localOf } from "./words";

/** "again": connected before on another phone, or before a backup was restored: the access is never in a backup. */
export type AppStatus = Exclude<ConnectionState, "none"> | "again";

/** A brand that the athlete has connected, whatever became of it since. */
export interface ConnectedApp {
  readonly brand: Brand;
  readonly status: AppStatus;
  /** The last time that everything was read; null before the first. */
  readonly readAt: string | null;
  /** When what is oldest is lost; null for a brand that keeps everything. */
  readonly limit: ReadingLimit | null;
  /** How many days the brand keeps, with `limit`. */
  readonly keptDays: number;
  readonly missed: MissedDays | null;
  readonly run: BrandRun;
  /** It has given no good answer for long, and nothing says why: Withings does not tell an access that has ended. */
  readonly silent: boolean;
}

/** After how many days without a reading a brand that does not answer is said not to. */
const SILENT_DAYS = 7;

const readRows = (data: Database) => data.all(brandReadings);

/** What the phone, the logbook and the last reading say together. */
export function connectedApp(
  brand: Brand,
  state: ConnectionState,
  row: BrandReading | null,
  run: BrandRun,
  today: Day,
): ConnectedApp | null {
  // The logbook keeps where the reading of a brand is until the athlete disconnects it.
  const status = state !== "none" ? state : row && !run.leaving ? "again" : null;
  if (status === null) return null;
  const readAt = row?.readAt ?? null;
  const limit = readingLimit(brand, readAt, timeZone());
  const missed = row?.missedFrom && row.missedTo ? { from: row.missedFrom, to: row.missedTo } : null;
  const readOn = readAt === null ? null : localOf(readAt).day;
  return {
    brand,
    status,
    readAt,
    limit,
    keptDays: limit && readOn ? dayNumber(limit.before) - dayNumber(readOn) : 0,
    missed,
    run,
    silent:
      status === "connected" &&
      run.ended?.cut === "unavailable" &&
      readOn !== null &&
      addDays(readOn, SILENT_DAYS) <= today,
  };
}

/** Those that the athlete has connected; undefined until it is known, and in a browser. */
export function useConnectedApps(): readonly ConnectedApp[] | undefined {
  const states = useStore(connections);
  const runs = useStore(readings);
  const rows = useData(readRows);
  const today = useToday();
  if (!states || !rows) return undefined;
  return BRANDS.flatMap((brand) => {
    const row = rows.find(({ id }) => id === brand) ?? null;
    return connectedApp(brand, states[brand], row, runs[brand], today) ?? [];
  });
}

/** The brand of an address, « /profile/apps/polar »; null for any other word. */
export const brandOf = (word: string): Brand | null => BRANDS.find((brand) => brand === word) ?? null;
