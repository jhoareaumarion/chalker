import type { BackupFiles } from "../backup/backup";
import type { Picked } from "../restore/restoring";
import { store } from "../store";
import type { LogbookFile } from "./phone";

/** Why nothing was chosen, when the athlete did not just leave the window. */
export type FileProblem = "not-a-backup" | "unreadable";

/** A file that the athlete kept, for src/restore/: the backups of this phone stay as they are. */
const picked = (phone: LogbookFile, backup: Pick<BackupFiles, "remove">): Picked => ({
  receivedAt: null,
  local: true,
  async file(_, signal) {
    const stop = () => void phone.stopReceiving().catch(() => {});
    signal.addEventListener("abort", stop);
    try {
      signal.throwIfAborted();
      return (await phone.receive()).path;
    } finally {
      signal.removeEventListener("abort", stop);
    }
  },
  release: async () => void (await backup.remove()),
});

/** Android's window. Null when the athlete leaves it. */
export async function chooseFile(
  phone: LogbookFile,
  backup: Pick<BackupFiles, "remove">,
): Promise<Picked | FileProblem | null> {
  try {
    return (await phone.chooseSource()).chosen ? picked(phone, backup) : null;
  } catch (error) {
    return (error as { code?: string }).code === "not-a-backup" ? "not-a-backup" : "unreadable";
  }
}

/** What was chosen in Profil, for the page of the restore to take. */
export const chosenFile = store<Picked | null>(null);
