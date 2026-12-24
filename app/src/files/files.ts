import { backups } from "../backup/backup";
import { phone } from "../backup/phone";
import { database } from "../storage/storage";
import { logbookFile } from "./phone";
import { saving } from "./saving";
import { chooseFile } from "./source";

/** Those of the app: `useStore(copies)`. */
export const copies = saving(logbookFile, backups, database);

export const chooseBackupFile = () => chooseFile(logbookFile, phone);
