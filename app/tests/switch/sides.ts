import { type MadeCopy, makeCopy } from "../../src/site-copy/copy";
import { Database } from "../../src/storage/database";
import { IMPORTED, openFile } from "../../src/storage/open";
import type { Sqlite } from "../../src/storage/sqlite";
import { compare } from "../../src/switch/compare";
import { newSwitch, withSite } from "../../src/switch/place";
import { copyCatalogues, exported, type Loose, siteOf } from "../site-copy/made-up-site";
import { newSqlite } from "../storage/node";

// A phone with a copy of the made-up site, and the site as it is later.

export const uuid = (n: number) => `01900000-0000-7000-b000-${String(n).padStart(12, "0")}`;

export const pause = () => new Promise((resolve) => setTimeout(resolve, 5));

/** The export with what the switch needs, changed by a test. */
export const site = (change: (document: Loose) => void = () => {}): Loose => {
  const document = { ...exported(), copy: "the-copy" };
  change(document);
  return document;
};

/** A session noted on the site: without parts, whose ids would be those of another one. */
export const sessionThere = (document: Loose, id: string, at: string) => {
  const one = { ...document.sessions[0], id, parts: [], plannedSets: [], createdAt: at, updatedAt: at };
  document.sessions.push(one);
  document.check.counts.sessions++;
  return one;
};

export async function copyOf(sqlite: Sqlite, document: Loose, records?: Loose[]): Promise<MadeCopy> {
  const { source } = siteOf(document, records);
  const copy = await makeCopy(source, sqlite, copyCatalogues, () => {}, new AbortController().signal);
  if (!copy) throw new Error("The site is empty");
  return copy;
}

/** A phone whose logbook came from the site, then what is done on it. */
export async function phoneWithCopy() {
  const sqlite = await newSqlite();
  const phone = new Database(await openFile(sqlite));
  const { copiedAt: base } = await copyOf(sqlite, site());
  await phone.replaceWith(sqlite, IMPORTED);
  await pause();
  return { sqlite, phone, base };
}

/** A phone where a logbook was begun without the site. */
export async function phoneAlone() {
  const sqlite = await newSqlite();
  const phone = new Database(await openFile(sqlite));
  await phone.addSeed(copyCatalogues.movements, copyCatalogues.aliases, new Date().toISOString());
  return { sqlite, phone, base: null };
}

/** The fresh copy of the site compared with the phone. */
export async function compared(
  { sqlite, phone, base }: { sqlite: Sqlite; phone: Database; base: string | null },
  document: Loose = site(),
  known: Parameters<typeof compare>[3] = [],
) {
  const seen = phone.changes.get();
  const copy = await copyOf(sqlite, document);
  const comparison = await withSite(sqlite, (there) => compare(phone, there, base, known));
  const begun = newSwitch(copy, comparison.keeps === "site" ? "site" : "phone", comparison.there.rows, false);
  if (!begun) throw new Error("The site does not know the switch");
  return { ...comparison, copy, begun, seen };
}
