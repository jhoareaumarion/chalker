import { backing } from "../backup/automatically";
import { backups, KEPT } from "../backup/backup";
import { phone, type RestorableBackup } from "../backup/phone";
import { catalogues } from "../catalogues";
import { androidSqlite } from "../storage/android";
import { database } from "../storage/storage";
import { type Picked, restoring } from "./restoring";

/** The restore of the app: `useStore(restore)`. */
export const restore = restoring(backups, androidSqlite, database, () => catalogues);

/** One of the homelab, chosen in the list of this account, whose first one is `newest`. */
export const fromTheHomelab = (one: RestorableBackup, newest: RestorableBackup, account: string): Picked => ({
  receivedAt: one.receivedAt,
  async file(onProgress, signal) {
    const progress = await phone.addListener("received", ({ done, total }) => onProgress(done, total));
    const stop = () => void phone.stopReceiving().catch(() => {});
    signal.addEventListener("abort", stop);
    try {
      signal.throwIfAborted();
      return (await phone.receive({ id: one.id, size: one.size, sha256: one.sha256 })).path;
    } finally {
      signal.removeEventListener("abort", stop);
      await progress.remove().catch(() => {});
    }
  },
  release: async () => void (await phone.remove()),
  backups: {
    hold: () => phone.restoring({ id: newest.id, receivedAt: newest.receivedAt, size: newest.size, account }),
    release: () => phone.notRestored(),
    goOn: (key) => backing.restored(newest, account, key === KEPT ? null : key),
  },
});
