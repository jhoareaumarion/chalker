// What the page Nouveautés shows, all of it in the built app. A release writes built.json before the build
// (.github/scripts/changelog.py app); any other build has the committed one, empty, and then shows the history of the
// site as its file holds it, up to where it was written by hand.
import history from "../../../src/Chalker.Web/Changelog/changelog.json";
import type { ChangelogEntry, ChangelogMinor } from "../rules/changelog";
import built from "./built.json";

export interface ChangelogSource {
  /** The version of this build; null outside a release. */
  installed: string | null;
  /** The entries of the versions of the app, newest first. */
  versions: readonly ChangelogEntry[];
  site: { entries: readonly ChangelogEntry[]; minors: readonly ChangelogMinor[] };
}

const release = built as { installed: string | null; versions: ChangelogEntry[]; site: ChangelogSource["site"] | null };

export const changelogSource: ChangelogSource = {
  installed: release.installed,
  versions: release.versions,
  site: release.site ?? { minors: [], ...history },
};
