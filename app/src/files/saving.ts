import { type Backups, KEPT } from "../backup/backup";
import { today } from "../clock";
import type { Database } from "../storage/database";
import { store } from "../store";
import type { LogbookFile } from "./phone";
import { readableCopy } from "./readable";

export type CopyKind = "protected" | "readable";

export type SavingState =
  | { readonly at: "none" }
  | { readonly at: "saving"; readonly kind: CopyKind }
  | { readonly at: "saved"; readonly kind: CopyKind; readonly name: string }
  | { readonly at: "failed" };

const files = {
  protected: { extension: "sauvegarde", type: "application/octet-stream" },
  readable: { extension: "json", type: "application/json" },
} as const;

const none: SavingState = { at: "none" };

/**
 * Saving a copy of the logbook where the athlete says (7 to 7d of sauvegarde-ecrans.html). The data is only read. A file
 * is only announced as saved once it was read back whole, and one that is not is deleted.
 */
export function saving(
  phone: Pick<LogbookFile, "chooseDestination" | "write" | "writeBackup" | "discard">,
  backups: Pick<Backups, "make">,
  data: () => Promise<Database>,
) {
  const state = store<SavingState>(none);
  /** From the window of Android to the end: one at a time. */
  let busy = false;

  const writeReadable = async () => {
    const pieces = await readableCopy(await data(), new Date().toISOString());
    let answer: { name?: string } = {};
    for (const [at, text] of pieces.entries()) answer = await phone.write({ text, last: at === pieces.length - 1 });
    return answer;
  };
  /** With the key of this phone, which the page is not given. */
  const writeProtected = async () => {
    await backups.make(KEPT);
    return phone.writeBackup();
  };

  return {
    get: state.get,
    subscribe: state.subscribe,

    async save(kind: CopyKind) {
      if (busy) return;
      busy = true;
      state.set(none);
      try {
        const { extension, type } = files[kind];
        const asked = `chalker-${today()}.${extension}`;
        if (!(await phone.chooseDestination({ name: asked, type })).chosen) return;
        state.set({ at: "saving", kind });
        const { name } = await (kind === "protected" ? writeProtected() : writeReadable());
        state.set({ at: "saved", kind, name: name ?? asked });
      } catch {
        await phone.discard().catch(() => {});
        state.set({ at: "failed" });
      } finally {
        busy = false;
      }
    },

    /** The page is left: what it said is not said again. */
    seen() {
      if (state.get().at !== "saving") state.set(none);
    },
  };
}
