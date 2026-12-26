import { registerPlugin } from "@capacitor/core";
import type { BookedEvent } from "../rules/bookings";

/**
 * - "off": Peppy is not connected, and nothing was read;
 * - "refused": Android does not let the app read the calendars;
 * - "missing": the phone has no calendar « Peppy »;
 * - "read": `events` holds every event of it from today on, or of all of them when there are several.
 */
export type CalendarReading =
  | { readonly state: "off" | "refused" | "missing" }
  | { readonly state: "read"; readonly events: readonly BookedEvent[] };

export interface PeppyPhone {
  state(): Promise<{ connected: boolean }>;
  /**
   * Asks Android for the permission, when it is still to be given; with it, Peppy is connected. `asks`: refused, but
   * Android would ask again; without it only the settings of Android give it.
   */
  connect(): Promise<{ connected: boolean; asks: boolean }>;
  disconnect(): Promise<void>;
  /** The page of Chalker in the settings of Android. */
  openSettings(): Promise<void>;
  read(): Promise<CalendarReading>;
}

/** PeppyCalendar.java: it gives nothing of the other calendars. */
export const peppyPhone = registerPlugin<PeppyPhone>("PeppyCalendar");
