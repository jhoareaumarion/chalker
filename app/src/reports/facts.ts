import { aboutPhone, account } from "../account/account";
import { backing } from "../backup/automatically";
import { peppy } from "../bookings/automatically";
import { timeZone } from "../clock";
import { connections } from "../connections/connections";
import { readings } from "../readings/automatically";
import { reminderState } from "../reminders/reminders";
import { migrations } from "../storage/migrations/migrations";
import type { Facts } from "./diagnosis";

/** The facts of the phone as they are now. */
export async function readFacts(): Promise<Facts> {
  const { connected, reading } = peppy.get();
  return {
    about: await aboutPhone(),
    userAgent: navigator.userAgent,
    screen: {
      width: innerWidth,
      height: innerHeight,
      ratio: devicePixelRatio,
      dark: matchMedia("(prefers-color-scheme: dark)").matches,
    },
    language: navigator.language,
    zone: timeZone(),
    database: migrations.length,
    online: navigator.onLine,
    account: account.get().state,
    backups: backing.get(),
    connections: connections.get(),
    readings: readings.get(),
    peppy: { connected, reading },
    reminders: reminderState.get(),
  };
}
