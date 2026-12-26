import type { MadeCopy } from "../site-copy/copy";
import { Database, save } from "../storage/database";
import { IMPORTED } from "../storage/open";
import type { Sqlite } from "../storage/sqlite";
import { type CopyDifference, type LeftOut, type SiteSwitch, siteSwitches } from "../storage/tables";
import { missingHere } from "./check";
import { receivedChanges } from "./received";

// Puts in place what was compared: the copy of the site, which is in `IMPORTED`, or this logbook with what it lacked. Each
// takes `seen`, what `Database.changes` was before the comparison, and changes nothing when the logbook moved since.

/** What a checked copy begins. Null from a site that does not know the switch. */
export function newSwitch(
  { given, copiedAt, figures }: MadeCopy,
  kept: SiteSwitch["kept"],
  leftOut: readonly LeftOut[],
  first: boolean,
): SiteSwitch | null {
  if (given === null) return null;
  const nothingYet = { backupId: null, backupReceivedAt: null, askedAt: null, switchedAt: null, deletionFrom: null };
  return { ...given, copiedAt, figures, kept, leftOut, first, ...nothingYet };
}

/** Works on the copy that is aside: it is closed at the end, as `Database.replaceWith` needs it. */
export async function withSite<T>(sqlite: Sqlite, work: (site: Database) => Promise<T>): Promise<T> {
  const site = new Database(await sqlite.open(IMPORTED));
  try {
    return await work(site);
  } finally {
    await site.close();
  }
}

/**
 * The logbook of the site takes the place of this one, with what only this phone received since `base`, the date of the
 * former copy. False: compare again.
 */
export async function keepSites(
  phone: Database,
  sqlite: Sqlite,
  begun: SiteSwitch,
  seen: number,
  base: string | null,
): Promise<boolean> {
  await withSite(sqlite, async (site) =>
    site.write(...(await receivedChanges(phone, site, base)), save(siteSwitches, begun)),
  );
  return phone.replaceWith(sqlite, IMPORTED, seen);
}

/**
 * This logbook stays, with what only the site received, and is checked: what is not here is given back, and the passage
 * is not begun. False: compare again. `site_copies` keeps its date: what was noted before today is not on the site.
 */
export async function keepPhones(
  phone: Database,
  sqlite: Sqlite,
  begun: SiteSwitch,
  seen: number,
): Promise<readonly CopyDifference[] | false> {
  const logbook = phone.logbook.get();
  const missing = await withSite(sqlite, async (site) => {
    const received = await receivedChanges(site, phone);
    if (!(await phone.writeIf(seen, ...received))) return false;
    // A site and a logbook that both have it in the end, whatever was read meanwhile.
    const left = await missingHere(phone, site, begun.leftOut);
    const still = (await receivedChanges(site, phone)).length;
    if (still === 0) return left;
    const [there] = await site.query("select (select count(*) from workouts) + (select count(*) from nights) as n");
    const all = Number(there?.n);
    const lost: CopyDifference = {
      area: "watch",
      site: String(all),
      here: String(all - still),
      unit: null,
      missing: [],
      changed: [],
    };
    return [...left, lost];
  });
  if (missing === false || missing.length > 0) return missing;
  if (!(await phone.writeIn(logbook, save(siteSwitches, begun)))) return false;
  await sqlite.remove(IMPORTED).catch(() => {}); // else at the next opening
  return [];
}
