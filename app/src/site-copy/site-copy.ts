import { apiFetch, HomelabError } from "../account/account";
import { catalogues } from "../catalogues";
import { androidSqlite } from "../storage/android";
import { database } from "../storage/storage";
import { CopyError, type CopyProblem, type CopySource } from "./copy";
import { siteCopying } from "./copying";
import { newTurn } from "./turn";

const problems: Record<HomelabError["problem"], CopyProblem> = {
  offline: "network",
  "signed-out": "signedOut",
  "not-member": "refused",
  "unknown-athlete": "noLogbook",
  unavailable: "unavailable",
};

/** The export of the site, as the athlete who is signed in. */
export const siteSource: CopySource = {
  async *read(path, signal) {
    try {
      const response = await apiFetch(`/api/v1${path}`, { signal });
      // Deleted since a switch, or never there: there is nothing to copy.
      if (response.status === 410) throw new CopyError("noLogbook");
      // 429: the export asked before is not over.
      if (!response.ok) throw new CopyError(response.status === 429 ? "unavailable" : "unreadable");
      const reader = response.body?.getReader();
      if (!reader) throw new CopyError("unreadable");
      try {
        for (;;) {
          const { done, value } = await reader.read();
          if (done) return;
          yield value;
        }
      } finally {
        await reader.cancel().catch(() => {});
      }
    } catch (error) {
      throw error instanceof HomelabError ? new CopyError(problems[error.problem], error) : error;
    }
  },
};

export const copyCatalogues = () => ({
  movements: catalogues.movements,
  aliases: catalogues.aliases,
  skills: catalogues.skills,
});

/** Of all that makes a copy, the import and the switch (src/switch/). */
export const copyTurn = newTurn();

/** The copy of the logbook of the site: `useStore(siteCopy)`. */
export const siteCopy = siteCopying(siteSource, androidSqlite, database, copyCatalogues, copyTurn);
