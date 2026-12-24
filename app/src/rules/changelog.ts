import { compareText } from "./strings";

// What each version of the site changed, grouped by minor version and by page: `Changelog` of
// Chalker.Web/Operations (ADR 0033, ADR 0050). The versions of the app are grouped by page the same way.

export interface ChangelogEntry {
  readonly version: string;
  readonly date: string;
  /** One page, or two: "Skills, Accueil". */
  readonly area: string;
  readonly text: string;
}

export interface ChangelogMinor {
  readonly version: string;
  readonly date: string;
  readonly title: string | null;
}

export interface ChangelogItem {
  readonly text: string;
  readonly version: string;
  readonly alsoPage: string | null;
}

export interface ChangelogPage {
  readonly page: string;
  readonly items: readonly ChangelogItem[];
}

export interface ChangelogSince {
  readonly after: string;
  readonly pages: readonly ChangelogPage[];
}

export interface ChangelogDelivery {
  readonly minor: ChangelogMinor;
  readonly count: number;
  readonly pages: readonly ChangelogPage[];
  /** "X.Y" of the minor. */
  readonly name: string;
}

export interface ChangelogDay {
  readonly date: string;
  readonly versions: number;
  readonly pages: readonly ChangelogPage[];
}

export interface ChangelogView {
  readonly since: ChangelogSince | null;
  readonly deliveries: readonly ChangelogDelivery[];
  readonly days: readonly ChangelogDay[];
}

/** The pages in the order of the navigation, "Application" last. */
const PAGES = ["Accueil", "Séances", "Haltéro", "Skills", "Profil", "Application"];

/** The last version of the history, before the first minor of ADR 0050: these are grouped by day. */
const HISTORY_MINOR = 128;

const numbers = (version: string) => version.split(".").map(Number);

export function changelogCompareVersions(left: string, right: string): number {
  const other = numbers(right);
  for (const [at, value] of numbers(left).entries()) {
    const difference = value - (other[at] ?? 0);
    if (difference !== 0) return difference;
  }
  return 0;
}

export const changelogMajorMinor = (version: string): string => numbers(version).slice(0, 2).join(".");

/** One block per page in the order of the navigation; an entry of two pages is under the first, newest first. */
export function changelogByPage(entries: readonly ChangelogEntry[]): readonly ChangelogPage[] {
  const items = [...entries]
    .sort((a, b) => changelogCompareVersions(b.version, a.version))
    .map((entry) => {
      const [first = "", second] = entry.area.split(", ").sort((a, b) => PAGES.indexOf(a) - PAGES.indexOf(b));
      return { page: first, item: { text: entry.text, version: entry.version, alsoPage: second ?? null } };
    });
  return [...new Set(items.map((item) => item.page))]
    .sort((a, b) => PAGES.indexOf(a) - PAGES.indexOf(b))
    .map((page) => ({ page, items: items.filter((item) => item.page === page).map((item) => item.item) }));
}

/** ADR 0050 section 5: since the latest minor, each minor, then the history by day. */
export function changelogGroup(entries: readonly ChangelogEntry[], minors: readonly ChangelogMinor[]): ChangelogView {
  const ascending = [...minors].sort((a, b) => changelogCompareVersions(a.version, b.version));
  const past = entries.filter((entry) => {
    const [major, minor = 0] = numbers(entry.version);
    return major === 0 && minor <= HISTORY_MINOR;
  });
  const recent = entries.filter((entry) => !past.includes(entry));
  // An entry belongs to the first minor at or after its version; with none, it is since the latest minor.
  const minorOf = (entry: ChangelogEntry) =>
    ascending.find((minor) => changelogCompareVersions(minor.version, entry.version) >= 0);
  const since = recent.filter((entry) => !minorOf(entry));
  const last = ascending.at(-1);
  const deliveries = ascending
    .map((minor) => ({ minor, of: recent.filter((entry) => minorOf(entry) === minor) }))
    .filter(({ of }) => of.length > 0)
    .map(({ minor, of }) => ({
      minor,
      count: of.length,
      pages: changelogByPage(of),
      name: changelogMajorMinor(minor.version),
    }))
    .reverse();
  const days = [...new Set(past.map((entry) => entry.date))]
    .sort((a, b) => compareText(b, a))
    .map((date) => {
      const of = past.filter((entry) => entry.date === date);
      return { date, versions: new Set(of.map((entry) => entry.version)).size, pages: changelogByPage(of) };
    });
  return {
    since:
      since.length === 0
        ? null
        : {
            after: last ? changelogMajorMinor(last.version) : `0.${HISTORY_MINOR}`,
            pages: changelogByPage(since),
          },
    deliveries,
    days,
  };
}

/** What the page shows of a file: its entries newest first, then grouped. */
export function changelogOf(entries: readonly ChangelogEntry[], minors: readonly ChangelogMinor[]): ChangelogView {
  return changelogGroup(
    [...entries].sort((a, b) => changelogCompareVersions(b.version, a.version)),
    minors,
  );
}
